using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;
using Klikspoor.Core.Text;

namespace Klikspoor.Capture;

/// <summary>
/// Turns clicks into saved steps. One thread takes the screenshots and another writes them,
/// so a slow disk does not delay the next screenshot. Every action passes both threads in order.
/// </summary>
public sealed class StepRecorder
{
    // Bounds the memory use: one uncompressed 4K image takes about 33 MB.
    private const int MaximumWaitingImages = 12;

    private readonly GuideStore store;
    private readonly IScreenCapturer capturer;
    private readonly IElementFinder elements;
    private readonly DoubleClickDetector doubleClicks;
    private readonly Func<PixelPoint, bool> isOwnWindow;
    private readonly BlockingCollection<Action> captureQueue = [];
    private readonly BlockingCollection<Action> saveQueue = new(MaximumWaitingImages);
    private readonly Task work;
    private Guid lastClickStep;
    private volatile bool isPaused;

    public StepRecorder(
        Guide guide, GuideStore store, IScreenCapturer capturer, IElementFinder elements,
        DoubleClickDetector doubleClicks, Func<PixelPoint, bool> isOwnWindow)
    {
        Guide = guide;
        this.store = store;
        this.capturer = capturer;
        this.elements = elements;
        this.doubleClicks = doubleClicks;
        this.isOwnWindow = isOwnWindow;
        work = Task.WhenAll(
            StartThread(RunCaptures, "Klikspoor schermbeeld", ThreadPriority.AboveNormal),
            StartThread(() => RunAll(saveQueue), "Klikspoor opslag", ThreadPriority.BelowNormal));
    }

    /// <summary>Do not read the steps before <see cref="CompleteAsync"/> has finished.</summary>
    public Guide Guide { get; }

    public bool IsPaused
    {
        get => isPaused;
        set => isPaused = value;
    }

    /// <summary>Raised on a background thread with the new number of steps.</summary>
    public event Action<int>? StepCountChanged;

    /// <summary>Raised on a background thread after the screenshot of a click, with its place on the virtual desktop.</summary>
    public event Action<PixelPoint>? ClickCaptured;

    /// <summary>Raised on a background thread when a click could not become a step.</summary>
    public event Action? StepFailed;

    /// <summary>Returns at once, so the mouse hook can call it.</summary>
    public void AddClick(MouseClick click)
    {
        if (!isPaused)
        {
            captureQueue.Add(() => CaptureClick(click));
        }
    }

    public void AddScreenshot()
    {
        if (!isPaused)
        {
            captureQueue.Add(CaptureScreenshot);
        }
    }

    public void RemoveLastStep() => captureQueue.Add(() => saveQueue.Add(DeleteLastStep));

    /// <summary>Finishes all waiting actions. Stop the mouse hook first.</summary>
    public Task CompleteAsync()
    {
        captureQueue.CompleteAdding();
        return work;
    }

    private void RunCaptures()
    {
        try
        {
            RunAll(captureQueue);
        }
        finally
        {
            saveQueue.CompleteAdding();
        }
    }

    private static void RunAll(BlockingCollection<Action> queue)
    {
        foreach (var action in queue.GetConsumingEnumerable())
        {
            action();
        }
    }

    private void CaptureClick(MouseClick click)
    {
        if (isOwnWindow(click.Position))
        {
            doubleClicks.Reset();
            return;
        }

        if (doubleClicks.IsSecondClick(click))
        {
            var id = lastClickStep;
            saveQueue.Add(() => MarkDoubleClick(id));
            ClickCaptured?.Invoke(click.Position);
            return;
        }

        var step = new Step { Button = click.Button };
        lastClickStep = step.Id;
        // Start searching before the screenshot: the element may be gone right after the click.
        var lookup = elements.Find(click.Position);
        Capture(step, lookup, () => capturer.CaptureClick(click.Position), click.Position);
        ClickCaptured?.Invoke(click.Position);
    }

    private void CaptureScreenshot() =>
        Capture(new Step { Title = StepText.Screenshot }, elements.Find(null), capturer.CaptureCurrent, null);

    private void Capture(Step step, ElementLookup lookup, Func<CapturedImage> capture, PixelPoint? click)
    {
        try
        {
            var image = capture();
            step.ClickPosition = click is { } position ? image.Area.ToRelative(position) : null;
            step.WindowTitle = image.WindowTitle;
            step.Scale = image.Scale;
            saveQueue.Add(() => SaveStep(step, lookup, image));
        }
        catch (Exception ex) when (ex is Win32Exception or OutOfMemoryException)
        {
            StepFailed?.Invoke();
        }
    }

    private void SaveStep(Step step, ElementLookup lookup, CapturedImage image)
    {
        // Both tasks have their own time limit, so this never waits long.
        if (step.Button is { } button)
        {
            var element = lookup.Element.GetAwaiter().GetResult();
            step.ElementName = element?.Name;
            step.ElementType = element?.Kind;
            step.ElementArea = element?.Area is { } area ? ToImage(area, image) : null;
            step.Title = StepText.ForClick(button, step.ElementName, step.ElementType);
        }

        foreach (var password in lookup.PasswordAreas.GetAwaiter().GetResult())
        {
            if (ToImage(password, image) is { } visible)
            {
                step.Annotations.Add(new Annotation
                {
                    Type = AnnotationType.Blur,
                    Position = new PixelPoint(visible.X, visible.Y),
                    Size = new PixelSize(visible.Width, visible.Height),
                });
            }
        }

        step.Order = Guide.Steps.Count + 1;
        step.ImageFileName = $"{step.Id}.png";
        try
        {
            store.SaveImage(Guide.Id, step.ImageFileName, stream => WritePng(image, stream));
            Guide.Steps.Add(step);
            store.Save(Guide);
            StepCountChanged?.Invoke(Guide.Steps.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Guide.Steps.Remove(step);
            StepFailed?.Invoke();
        }
    }

    /// <summary>Returns the part that is in the image, or null when nothing of it is.</summary>
    private static PixelRect? ToImage(PixelRect desktopArea, CapturedImage image)
    {
        var visible = desktopArea.Intersect(image.Area);
        return visible.Width > 0 && visible.Height > 0
            ? new PixelRect(visible.X - image.Area.X, visible.Y - image.Area.Y, visible.Width, visible.Height)
            : null;
    }

    private void MarkDoubleClick(Guid stepId)
    {
        // The step is missing when its screenshot failed or when the user removed it.
        if (Guide.Steps.LastOrDefault() is { Button: { } button } step && step.Id == stepId)
        {
            step.Title = StepText.ForClick(button, step.ElementName, step.ElementType, isDoubleClick: true);
            TrySaveGuide();
        }
    }

    private void DeleteLastStep()
    {
        if (Guide.Steps.LastOrDefault() is not { } step)
        {
            return;
        }

        Guide.Steps.Remove(step);
        if (TrySaveGuide())
        {
            try
            {
                store.DeleteImage(Guide.Id, step.ImageFileName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StepFailed?.Invoke();
            }
        }

        StepCountChanged?.Invoke(Guide.Steps.Count);
    }

    private bool TrySaveGuide()
    {
        try
        {
            store.Save(Guide);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StepFailed?.Invoke();
            return false;
        }
    }

    private static void WritePng(CapturedImage image, Stream stream)
    {
        var bitmap = BitmapSource.Create(
            image.Area.Width, image.Area.Height, 96, 96, PixelFormats.Bgr32, null, image.Pixels, image.Stride);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);
    }

    private static Task StartThread(Action action, string name, ThreadPriority priority)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        { IsBackground = true, Name = name, Priority = priority }.Start();
        return completion.Task;
    }
}
