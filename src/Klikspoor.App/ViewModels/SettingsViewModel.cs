using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Klikspoor.Core.Model;
using Klikspoor.Core.Storage;

namespace Klikspoor.App.ViewModels;

/// <summary>Saves every change at once.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore store;

    /// <summary>Raised after every change of a setting.</summary>
    public event Action? Changed;

    [ObservableProperty]
    private string error = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHotkeyError))]
    private string hotkeyError = "";

    public SettingsViewModel(SettingsStore store)
    {
        this.store = store;
        Current = store.Load();
    }

    public AppSettings Current { get; private set; }

    public bool CaptureScreen
    {
        get => Current.CaptureMode == CaptureMode.Screen;
        set => SetMode(value ? CaptureMode.Screen : CaptureMode.ActiveWindow);
    }

    public bool CaptureActiveWindow
    {
        get => Current.CaptureMode == CaptureMode.ActiveWindow;
        set => SetMode(value ? CaptureMode.ActiveWindow : CaptureMode.Screen);
    }

    public Hotkey? StartStopHotkey
    {
        get => Current.StartStopHotkey;
        set => Update(Current with { StartStopHotkey = value });
    }

    public bool HasHotkeyError => HotkeyError.Length > 0;

    public string StartHint => StartStopHotkey is { } hotkey ? $"of druk op {hotkey}" : "";

    public Hotkey? PauseHotkey
    {
        get => Current.PauseHotkey;
        set => Update(Current with { PauseHotkey = value });
    }

    public Hotkey? ScreenshotHotkey
    {
        get => Current.ScreenshotHotkey;
        set => Update(Current with { ScreenshotHotkey = value });
    }

    public void SaveBar(PixelPoint position, bool isCompact) =>
        Update(Current with { BarPosition = position, IsBarCompact = isCompact });

    public void SaveCover(bool isShown) => Update(Current with { ShowsCover = isShown });

    public void SaveTemplate(Guid? id) => Update(Current with { TemplateId = id });

    public void SaveCredit(bool isShown) => Update(Current with { ShowsCredit = isShown });

    public void ResetHotkeys()
    {
        var standard = new AppSettings();
        Update(Current with
        {
            StartStopHotkey = standard.StartStopHotkey,
            PauseHotkey = standard.PauseHotkey,
            ScreenshotHotkey = standard.ScreenshotHotkey,
        });
    }

    private void SetMode(CaptureMode mode) => Update(Current with { CaptureMode = mode });

    private void Update(AppSettings settings)
    {
        if (settings == Current)
        {
            return;
        }

        Current = settings;
        OnPropertyChanged(string.Empty);
        Changed?.Invoke();
        try
        {
            store.Save(settings);
            Error = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "De instellingen konden niet worden opgeslagen.";
        }
    }
}
