using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Klikspoor.Capture;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.App.ViewModels;

public sealed partial class MainViewModel(GuideStore store, RenderPalette palette) : ObservableObject
{
    private const int PreviewWidth = 960;

    private readonly ElementFinder elements = new();
    private MouseHook? hook;
    private StepRecorder? recorder;
    private ScreenCapturer? capturer;
    private int failedSteps;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
    [NotifyPropertyChangedFor(nameof(Status), nameof(IsIdle), nameof(HasPreviews))]
    private bool isRecording;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
    [NotifyPropertyChangedFor(nameof(Status))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private int stepCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private bool isFinished;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string error = "";

    public ObservableCollection<StepPreview> Previews { get; } = [];

    public bool IsIdle => !IsRecording;

    public bool HasError => Error.Length > 0;

    public bool HasPreviews => !IsRecording && Previews.Count > 0;

    public string Status => (IsRecording, IsBusy, IsFinished, StepCount) switch
    {
        (true, true, _, _) => "De laatste beelden worden opgeslagen",
        (true, _, _, 0) => "Opname loopt",
        (true, _, _, _) => $"Stap {StepCount} vastgelegd",
        (_, _, true, 0) => "Er zijn geen stappen vastgelegd",
        (_, _, true, 1) => "Je opname met 1 stap is klaar",
        (_, _, true, _) => $"Je opname met {StepCount} stappen is klaar",
        _ => "Klikspoor legt elke klik vast, op elk scherm.",
    };

    private bool CanStart => !IsRecording && !IsBusy;

    private bool CanStop => IsRecording && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        Previews.Clear();
        Error = "";
        failedSteps = 0;
        StepCount = 0;
        IsFinished = false;

        var guide = new Guide { Title = $"Handleiding {DateTime.Now:dd-MM-yyyy HH:mm}" };
        var newCapturer = new ScreenCapturer(CaptureMode.Screen);
        var newRecorder = new StepRecorder(
            guide, store, newCapturer, elements, DoubleClickDetector.FromWindowsSettings(), OwnWindows.Contains);
        var ui = SynchronizationContext.Current!;
        newRecorder.StepCountChanged += count => ui.Post(_ => StepCount = count, null);
        newRecorder.StepFailed += () => ui.Post(_ => ReportFailedStep(), null);

        // Takes this window out of the screenshots before the first click.
        IsRecording = true;
        try
        {
            newCapturer.Prepare();
            elements.Prepare();
            hook = new MouseHook(newRecorder.AddClick);
        }
        catch (Win32Exception)
        {
            _ = newRecorder.CompleteAsync();
            newCapturer.Dispose();
            IsRecording = false;
            Error = "Windows staat het opnemen niet toe. Vraag je IT-afdeling of beveiligingssoftware dit blokkeert.";
            return;
        }

        recorder = newRecorder;
        capturer = newCapturer;
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync()
    {
        if (hook is null || recorder is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            hook.Dispose();
            hook = null;
            var guide = recorder.Guide;
            await recorder.CompleteAsync();
            StepCount = guide.Steps.Count;
            IsFinished = true;
            IsRecording = false;
            await ShowPreviewsAsync(guide);
        }
        finally
        {
            recorder = null;
            capturer?.Dispose();
            capturer = null;
            IsRecording = false;
            IsBusy = false;
        }
    }

    private async Task ShowPreviewsAsync(Guide guide)
    {
        foreach (var step in guide.Steps)
        {
            try
            {
                var path = store.GetImagePath(guide.Id, step.ImageFileName);
                var image = await Task.Run(() => StepRenderer.Render(StepRenderer.LoadImage(path), step, palette, PreviewWidth));
                Previews.Add(new StepPreview(step.Order, step.Title, image));
                OnPropertyChanged(nameof(HasPreviews));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Error = "Niet alle beelden kunnen worden geopend. De opname zelf is wel bewaard.";
            }
        }
    }

    private void ReportFailedStep()
    {
        failedSteps++;
        Error = failedSteps == 1
            ? "1 klik is niet opgeslagen. Is de schijf vol?"
            : $"{failedSteps} klikken zijn niet opgeslagen. Is de schijf vol?";
    }
}

public sealed record StepPreview(int Number, string Title, BitmapSource Image);
