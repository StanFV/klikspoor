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

public enum RecordingState
{
    Idle,
    Countdown,
    Recording,
    Paused,
    Saving,
}

public sealed partial class MainViewModel(GuideStore store, SettingsViewModel settings, RenderPalette palette) : ObservableObject
{
    private const int PreviewWidth = 960;
    private const int CountdownSeconds = 3;

    private readonly ElementFinder elements = new();
    private CancellationTokenSource? countdownCancellation;
    private MouseHook? hook;
    private StepRecorder? recorder;
    private ScreenCapturer? capturer;
    private int failedSteps;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand), nameof(CancelCountdownCommand), nameof(TogglePauseCommand), nameof(TakeScreenshotCommand), nameof(RemoveLastStepCommand))]
    [NotifyPropertyChangedFor(nameof(IsActive), nameof(HasPreviews), nameof(Status), nameof(BarTitle), nameof(BarText))]
    private RecordingState state;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveLastStepCommand))]
    [NotifyPropertyChangedFor(nameof(Status), nameof(BarTitle), nameof(BarText))]
    private int stepCount;

    [ObservableProperty]
    private int countdown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private bool isFinished;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(BarText))]
    private string error = "";

    /// <summary>Raised on the interface thread with the place of a captured click.</summary>
    public event Action<PixelPoint>? ClickCaptured;

    public SettingsViewModel Settings => settings;

    public ObservableCollection<StepPreview> Previews { get; } = [];

    /// <summary>From the countdown until everything has been saved.</summary>
    public bool IsActive => State != RecordingState.Idle;

    public bool HasError => Error.Length > 0;

    public bool HasPreviews => !IsActive && Previews.Count > 0;

    public string Status => (IsFinished, StepCount) switch
    {
        (true, 0) => "Er zijn geen stappen vastgelegd",
        (true, 1) => "Je opname met 1 stap is klaar",
        (true, _) => $"Je opname met {StepCount} stappen is klaar",
        _ => "Klikspoor legt elke klik vast, op elk scherm.",
    };

    public string BarTitle => State == RecordingState.Saving ? "Opslaan" : StepCount == 0 ? "Opname aan" : $"Stap {StepCount}";

    public string BarText => State == RecordingState.Saving ? "nog even"
        : HasError ? "niet opgeslagen"
        : StepCount == 0 ? "nog geen stap" : "vastgelegd";

    private bool CanStart => State == RecordingState.Idle;

    private bool IsCountingDown => State == RecordingState.Countdown;

    private bool CanStop => State is RecordingState.Recording or RecordingState.Paused;

    private bool CanTakeScreenshot => State == RecordingState.Recording;

    private bool CanRemoveLastStep => State == RecordingState.Recording && StepCount > 0;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        Previews.Clear();
        Error = "";
        failedSteps = 0;
        StepCount = 0;
        IsFinished = false;
        Countdown = CountdownSeconds;
        State = RecordingState.Countdown;

        using var cancellation = countdownCancellation = new CancellationTokenSource();
        try
        {
            // Uses the time to wake up the browsers, so the first click has a name too.
            elements.Prepare();
            while (Countdown > 0)
            {
                await Task.Delay(1000, cancellation.Token);
                Countdown--;
            }
        }
        catch (OperationCanceledException)
        {
            State = RecordingState.Idle;
            return;
        }
        finally
        {
            countdownCancellation = null;
        }

        StartRecording();
    }

    [RelayCommand(CanExecute = nameof(IsCountingDown))]
    private void CancelCountdown() => countdownCancellation?.Cancel();

    private void StartRecording()
    {
        var guide = new Guide { Title = $"Handleiding {DateTime.Now:dd-MM-yyyy HH:mm}" };
        var newCapturer = new ScreenCapturer(settings.Current.CaptureMode);
        var newRecorder = new StepRecorder(
            guide, store, newCapturer, elements, DoubleClickDetector.FromWindowsSettings(), OwnWindows.Contains);
        var ui = SynchronizationContext.Current!;
        newRecorder.StepCountChanged += count => ui.Post(_ => StepCount = count, null);
        newRecorder.StepFailed += () => ui.Post(_ => ReportFailedStep(), null);
        newRecorder.ClickCaptured += point => ui.Post(_ => ClickCaptured?.Invoke(point), null);

        try
        {
            newCapturer.Prepare();
            hook = new MouseHook(newRecorder.AddClick);
        }
        catch (Win32Exception)
        {
            _ = newRecorder.CompleteAsync();
            newCapturer.Dispose();
            State = RecordingState.Idle;
            Error = "Windows staat het opnemen niet toe. Vraag je IT-afdeling of beveiligingssoftware dit blokkeert.";
            return;
        }

        recorder = newRecorder;
        capturer = newCapturer;
        State = RecordingState.Recording;
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync()
    {
        if (hook is null || recorder is null)
        {
            return;
        }

        State = RecordingState.Saving;
        try
        {
            hook.Dispose();
            hook = null;
            var guide = recorder.Guide;
            await recorder.CompleteAsync();
            StepCount = guide.Steps.Count;
            IsFinished = true;
            RemoveEmptyRecording(guide);
            State = RecordingState.Idle;
            await ShowPreviewsAsync(guide);
        }
        finally
        {
            recorder = null;
            capturer?.Dispose();
            capturer = null;
            State = RecordingState.Idle;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void TogglePause()
    {
        if (recorder is not null)
        {
            State = State == RecordingState.Paused ? RecordingState.Recording : RecordingState.Paused;
            recorder.IsPaused = State == RecordingState.Paused;
        }
    }

    [RelayCommand(CanExecute = nameof(CanTakeScreenshot))]
    private void TakeScreenshot() => recorder?.AddScreenshot();

    [RelayCommand(CanExecute = nameof(CanRemoveLastStep))]
    private void RemoveLastStep() => recorder?.RemoveLastStep();

    private void RemoveEmptyRecording(Guide guide)
    {
        try
        {
            store.DeleteIfEmpty(guide);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder does no harm.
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
            ? "1 stap is niet opgeslagen. Is de schijf vol?"
            : $"{failedSteps} stappen zijn niet opgeslagen. Is de schijf vol?";
    }
}

public sealed record StepPreview(int Number, string Title, BitmapSource Image);
