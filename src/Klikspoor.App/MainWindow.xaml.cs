using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Klikspoor.App.ViewModels;
using Klikspoor.Capture;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;
using Klikspoor.Export;

namespace Klikspoor.App;

public partial class MainWindow : Window
{
    private const int StartStopId = 1;
    private const int PauseId = 2;
    private const int ScreenshotId = 3;
    private const double LowWindow = 700;
    private const double TitleBarHeight = 36;
    private const double MinimumCard = 280;
    private const double CardGap = 20;
    private const double SideMargin = 48;

    private readonly GuideStore store;
    private readonly TemplateStore templates;
    private readonly RenderPalette palette;
    private readonly MainViewModel viewModel;
    private EditorWindow? editorWindow;
    private EditorViewModel? editor;
    private HotkeyManager? hotkeys;
    private RecordingBar? bar;
    private Queue<ClickRing> rings = [];
    private bool isChangingSettings;

    public MainWindow()
        : this(AppFolders.Standard)
    {
    }

    public MainWindow(AppFolders folders)
    {
        store = new GuideStore(folders.Guides);
        templates = new TemplateStore(folders.Templates);
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        var white = (Color)FindResource("WitColor");
        palette = new RenderPalette((Color)FindResource("KlikColor"), (Color)FindResource("NachtColor"), white, (FontFamily)FindResource("KlikspoorFont"));
        viewModel = new MainViewModel(store, new SettingsViewModel(new SettingsStore(folders.SettingsFile)));
        viewModel.Recorded += OnRecorded;
        viewModel.Library.Failed += message => viewModel.Error = message;
        viewModel.Library.Shown += () => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, UpdateCards);
        Loaded += async (_, _) => await viewModel.Library.RefreshAsync();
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
            editorWindow?.Hide();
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
            Window next = editorWindow is null ? this : editorWindow;
            next.Show();
            next.Activate();
        }

        RegisterHotkeys();
    }

    private void OnRecorded(Guide guide)
    {
        if (editor is null)
        {
            OpenEditor(guide);
            return;
        }

        try
        {
            editor.AddSteps(store.TakeSteps(guide, editor.Guide.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            editor.ImageError = "De nieuwe stappen konden niet worden toegevoegd. Ze staan als losse handleiding in het overzicht.";
        }
    }

    private void OpenEditor(Guide guide)
    {
        editor = new EditorViewModel(guide, store, palette);
        editor.RecordRequested += OnRecordRequested;
        editorWindow = new EditorWindow(
            editor, new ExportStyle(palette, (Color)FindResource("LijnBeeldColor"), (Color)FindResource("SchemerColor")), viewModel.Settings, templates);
        editorWindow.Closed += async (_, _) =>
        {
            editor = null;
            editorWindow = null;
            Show();
            Activate();
            await viewModel.Library.RefreshAsync(select: guide.Id);
        };

        // After a recording, the bar closes first and then shows this window.
        if (!viewModel.IsActive)
        {
            editorWindow.Show();
            Hide();
        }
    }

    private async void OnRecordRequested(bool severalSteps)
    {
        if (severalSteps)
        {
            await viewModel.StartCommand.ExecuteAsync(null);
        }
        else
        {
            await viewModel.TakeSingleScreenshotAsync();
        }
    }

    /// <summary>Smaller windows get a lower header, a shorter route and fewer cards beside each other.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var isLow = ActualHeight < LowWindow;
        Hero.Height = (isLow ? 200 : 308) - TitleBarHeight;
        HeroText.Margin = new Thickness(48, isLow ? 4 : 25, 0, 0);
        HeroTitle.FontSize = isLow ? 32 : 44;
        HeroSubtitle.FontSize = isLow ? 16 : 18;
        HeroActions.Margin = new Thickness(0, isLow ? 14 : 27, 0, 0);
    }

    private void OnListScrolled(object sender, ScrollChangedEventArgs e) => UpdateCards();

    /// <summary>Divides the width over cards of at least 280 wide and loads the images of the cards in and around the visible part.</summary>
    private void UpdateCards()
    {
        if (FindChild<UniformGrid>(GuideList) is not { } grid || FindChild<ScrollViewer>(GuideList) is not { ViewportHeight: > 0 } viewer)
        {
            return;
        }

        // The scroll bar stands in the margin of the window. The last card already has a gap of its own.
        var margin = SideMargin - CardGap - (viewer.ActualWidth - viewer.ViewportWidth);
        grid.Margin = grid.Margin with { Right = margin };
        viewer.UpdateLayout();
        grid.Columns = Math.Max(1, (int)(grid.ActualWidth / (MinimumCard + CardGap)));
        foreach (var card in viewModel.Library.Guides)
        {
            if (GuideList.ItemContainerGenerator.ContainerFromItem(card) is ListBoxItem { IsLoaded: true } item)
            {
                var top = item.TranslatePoint(default, GuideList).Y;
                card.SetNear(top < 2 * GuideList.ActualHeight && top + item.ActualHeight > -GuideList.ActualHeight);
            }
        }
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? FindChild<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void OnGuideClicked(object sender, MouseButtonEventArgs e)
    {
        // Only on a guide itself, not on the scroll bar.
        if (e.OriginalSource is FrameworkElement { DataContext: GuideCard card })
        {
            OpenGuide(card);
        }
    }

    private void OnGuideKeyDown(object sender, KeyEventArgs e)
    {
        if (viewModel.Library.Selected is not { } card || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        e.Handled = true;
        switch (e.Key)
        {
            case Key.Enter:
                OpenGuide(card);
                break;
            case Key.F2:
                Rename(card);
                break;
            case Key.Delete:
                Delete(card);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    /// <summary>The dots open the same menu as the right mouse button.</summary>
    private void OnMenuButton(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var card = (GuideCard)button.DataContext;
        viewModel.Library.Selected = card;
        OpenMenu((ContextMenu)FindResource("GuideMenu"), button);
    }

    private void OnOrderButton(object sender, RoutedEventArgs e) => OpenMenu(((Button)sender).ContextMenu!, (Button)sender);

    private static void OpenMenu(ContextMenu menu, Button button)
    {
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>Back to the place of the mouse, for the next time with the right mouse button.</summary>
    private void OnMenuClosed(object sender, RoutedEventArgs e) => ((ContextMenu)sender).Placement = PlacementMode.MousePoint;

    private void OnOrderModified(object sender, RoutedEventArgs e) => viewModel.Library.Order = LibraryOrder.Modified;

    private void OnOrderTitle(object sender, RoutedEventArgs e) => viewModel.Library.Order = LibraryOrder.Title;

    private void OnMenuOpen(object sender, RoutedEventArgs e) => OpenGuide(CardOf(sender));

    private void OnMenuRename(object sender, RoutedEventArgs e) => Rename(CardOf(sender));

    private async void OnMenuDuplicate(object sender, RoutedEventArgs e)
    {
        viewModel.Error = "";
        await viewModel.Library.DuplicateAsync(CardOf(sender));
        FocusSelected();
    }

    private void OnMenuDelete(object sender, RoutedEventArgs e) => Delete(CardOf(sender));

    private static GuideCard CardOf(object menuItem) => (GuideCard)((FrameworkElement)menuItem).DataContext;

    private async void Rename(GuideCard card)
    {
        if (TitleDialog.Ask(this, "Handleiding hernoemen", "Titel", card.Summary.Title) is { } title && title != card.Summary.Title)
        {
            viewModel.Error = "";
            await viewModel.Library.RenameAsync(card, title);
        }

        FocusSelected();
    }

    private async void Delete(GuideCard card)
    {
        if (ConfirmDialog.Ask(
            this, "Handleiding naar de prullenbak?", $"Je kunt \"{card.Summary.Title}\" terugzetten vanuit de prullenbak van Windows.", "Naar prullenbak"))
        {
            viewModel.Error = "";
            await viewModel.Library.DeleteAsync(card);
        }

        FocusSelected();
    }

    /// <summary>The list makes its cards anew after a change, so the keyboard would otherwise start at the top.</summary>
    private void FocusSelected() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (viewModel.Library.Selected is { } card)
        {
            GuideList.ScrollIntoView(card);
            (GuideList.ItemContainerGenerator.ContainerFromItem(card) as ListBoxItem)?.Focus();
        }
    });

    private void OpenGuide(GuideCard card)
    {
        try
        {
            viewModel.Error = "";
            OpenEditor(store.Load(card.Summary.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            viewModel.Error = "Deze handleiding kan niet worden geopend. Is hij gemaakt met een nieuwere versie van Klikspoor?";
        }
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
