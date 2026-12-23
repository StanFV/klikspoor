using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Klikspoor.App.ViewModels;
using Klikspoor.Capture;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.App;

public partial class MainWindow : Window
{
    private const int StartStopId = 1;
    private const int PauseId = 2;
    private const int ScreenshotId = 3;

    private readonly MainViewModel viewModel;
    private HotkeyManager? hotkeys;
    private RecordingBar? bar;
    private Queue<ClickRing> rings = [];
    private bool isChangingSettings;

    public MainWindow()
    {
        InitializeComponent();
        var white = (Color)FindResource("WitColor");
        viewModel = new MainViewModel(
            new GuideStore(AppFolders.Guides),
            new SettingsViewModel(new SettingsStore(AppFolders.SettingsFile)),
            new RenderPalette((Color)FindResource("KlikColor"), (Color)FindResource("NachtColor"), white, white, (FontFamily)FindResource("KlikspoorFont")));
        viewModel.PropertyChanged += OnViewModelChanged;
        viewModel.ClickCaptured += ShowRing;
        viewModel.Settings.Changed += RegisterHotkeys;
        DataContext = viewModel;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        hotkeys = new HotkeyManager(handle);
        HwndSource.FromHwnd(handle)!.AddHook(OnWindowMessage);
        RegisterHotkeys();
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!viewModel.IsActive)
        {
            return;
        }

        // Finish the recording first, so no captured step gets lost.
        e.Cancel = true;
        viewModel.CancelCountdownCommand.Execute(null);
        if (viewModel.StopCommand.CanExecute(null))
        {
            await viewModel.StopCommand.ExecuteAsync(null);
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        hotkeys?.Dispose();
        base.OnClosed(e);
        Application.Current.Shutdown();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsActive) || viewModel.IsActive == (bar is not null))
        {
            return;
        }

        if (viewModel.IsActive)
        {
            bar = new RecordingBar(viewModel);
            bar.Show();
            if (!bar.IsHiddenFromCapture)
            {
                viewModel.Error = "De opnamebalk kan op de beelden komen. Sleep hem uit de weg.";
            }

            rings = new Queue<ClickRing>(Enumerable.Range(0, 3).Select(_ => new ClickRing()).Where(r => r.IsHiddenFromCapture));
            Hide();
        }
        else
        {
            bar?.Close();
            bar = null;
            foreach (var ring in rings)
            {
                ring.Close();
            }

            rings.Clear();
            Show();
            Activate();
        }

        RegisterHotkeys();
    }

    /// <summary>Takes turns, so quick clicks each keep their own ring.</summary>
    private void ShowRing(PixelPoint click)
    {
        if (rings.TryDequeue(out var ring))
        {
            ring.ShowAt(click);
            rings.Enqueue(ring);
        }
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        isChangingSettings = true;
        RegisterHotkeys();
        new SettingsWindow(viewModel.Settings) { Owner = this }.ShowDialog();
        isChangingSettings = false;
        RegisterHotkeys();
    }

    private void RegisterHotkeys()
    {
        if (hotkeys is null)
        {
            return;
        }

        int[] ids = [StartStopId, PauseId, ScreenshotId];
        foreach (var id in ids)
        {
            hotkeys.Unregister(id);
        }

        var settings = viewModel.Settings.Current;
        Hotkey?[] wanted = [settings.StartStopHotkey, settings.PauseHotkey, settings.ScreenshotHotkey];
        var taken = new List<string>();
        for (var i = 0; i < ids.Length; i++)
        {
            if (wanted[i] is { IsValid: true } hotkey && !hotkeys.Register(ids[i], hotkey))
            {
                taken.Add(hotkey.ToString());
            }
        }

        viewModel.Settings.HotkeyError = taken.Count == 0
            ? ""
            : $"Al in gebruik: {string.Join(" en ", taken.Distinct())}. Kies een andere combinatie.";

        // The settings only need to know whether the hotkeys are free. Windows would otherwise keep the pressed keys from the fields.
        if (isChangingSettings)
        {
            hotkeys.Unregister(StartStopId);
        }

        // The other two only work during a recording, so leave them to other programs until then.
        if (!viewModel.IsActive)
        {
            hotkeys.Unregister(PauseId);
            hotkeys.Unregister(ScreenshotId);
        }
    }

    private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == HotkeyManager.WindowMessage)
        {
            ICommand? command = (int)wParam switch
            {
                StartStopId => viewModel.State switch
                {
                    RecordingState.Idle => viewModel.StartCommand,
                    RecordingState.Countdown => viewModel.CancelCountdownCommand,
                    _ => viewModel.StopCommand,
                },
                PauseId => viewModel.TogglePauseCommand,
                ScreenshotId => viewModel.TakeScreenshotCommand,
                _ => null,
            };
            if (command?.CanExecute(null) == true)
            {
                command.Execute(null);
            }

            handled = command is not null;
        }

        return 0;
    }
}
