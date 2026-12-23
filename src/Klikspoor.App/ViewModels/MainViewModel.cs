using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Klikspoor.Capture;
using Klikspoor.Core.Model;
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

public sealed partial class MainViewModel(GuideStore store, SettingsViewModel settings) : ObservableObject
{
    private const int CountdownSeconds = 3;

    private readonly ElementFinder elements = new();
    private CancellationTokenSource? countdownCancellation;
    private MouseHook? hook;
    private StepRecorder? recorder;
    private ScreenCapturer? capturer;
    private int failedSteps;
    private bool isSingleScreenshot;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand), nameof(CancelCountdownCommand), nameof(TogglePauseCommand), nameof(TakeScreenshotCommand), nameof(RemoveLastStepCommand))]
    [NotifyPropertyChangedFor(nameof(IsActive), nameof(Status), nameof(BarTitle), nameof(BarText))]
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

    public ObservableCollection<GuideSummary> Guides { get; } = [];

    public bool HasGuides => Guides.Count > 0;

    /// <summary>Raised after a recording with at least one step.</summary>
    public event Action<Guide>? Recorded;

    public string CountdownText => isSingleScreenshot ? "Screenshot komt zo" : "Opname begint zo";

    /// <summary>From the countdown until everything has been saved.</summary>
    public bool IsActive => State != RecordingState.Idle;

    public bool HasError => Error.Length > 0;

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
    private Task StartAsync() => RunAsync(isScreenshot: false);

    /// <summary>Makes one screenshot after the same countdown.</summary>
    public Task TakeSingleScreenshotAsync() => CanStart ? RunAsync(isScreenshot: true) : Task.CompletedTask;

    private async Task RunAsync(bool isScreenshot)
    {
        isSingleScreenshot = isScreenshot;
        OnPropertyChanged(nameof(CountdownText));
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
        if (isScreenshot && recorder is not null)
        {
            recorder.AddScreenshot();
            await StopAsync();
        }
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
            hook = isSingleScreenshot ? null : new MouseHook(newRecorder.AddClick);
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
        if (recorder is null)
        {
            return;
        }

        State = RecordingState.Saving;
        Guide? finished = null;
        try
        {
            hook?.Dispose();
            hook = null;
            var guide = recorder.Guide;
            await recorder.CompleteAsync();
            StepCount = guide.Steps.Count;
            IsFinished = true;
            RemoveEmptyRecording(guide);
            finished = guide;
        }
        finally
        {
            recorder = null;
            capturer?.Dispose();
            capturer = null;
            // Before the state changes, so the window knows which one to show.
            if (finished is { Steps.Count: > 0 })
            {
                Recorded?.Invoke(finished);
            }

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

    public async Task RefreshGuidesAsync()
    {
        try
        {
            var guides = await Task.Run(store.List);
            Guides.Clear();
            foreach (var guide in guides)
            {
                Guides.Add(guide);
            }

            OnPropertyChanged(nameof(HasGuides));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "De handleidingen kunnen niet worden gelezen. Heb je toegang tot de map?";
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
