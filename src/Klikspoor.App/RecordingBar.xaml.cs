using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Klikspoor.App.ViewModels;
using Klikspoor.Capture;
using Klikspoor.Core.Model;

namespace Klikspoor.App;

/// <summary>The floating bar. Drag it to move it and double-click it to change between full and compact.</summary>
public partial class RecordingBar : Window
{
    private const double BottomDistance = 28;
    private static readonly Size FullSize = new(576, 72);
    private static readonly Size CompactSize = new(176, 56);

    private readonly MainViewModel viewModel;
    private readonly nint handle;
    private bool isCompact;

    public RecordingBar(MainViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        handle = new WindowInteropHelper(this).EnsureHandle();
        OwnWindows.PreventActivation(handle);
        IsHiddenFromCapture = OwnWindows.SetHiddenFromCapture(handle, true);

        var settings = viewModel.Settings.Current;
        isCompact = settings.IsBarCompact;
        ApplySize();
        viewModel.PropertyChanged += OnViewModelChanged;
        UpdateLayoutForState();

        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Bottom - Height - BottomDistance;
        if (settings.BarPosition is { } position && IsReachable(position))
        {
            OwnWindows.MoveTo(handle, position);
        }
    }

    /// <summary>False when Windows could not keep the bar out of the screenshots.</summary>
    public bool IsHiddenFromCapture { get; }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ClickCount == 2)
        {
            ToggleCompact();
        }
        else
        {
            DragMove();
        }

        viewModel.Settings.SaveBar(GetPosition(), isCompact);
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel.PropertyChanged -= OnViewModelChanged;
        base.OnClosed(e);
    }

    /// <summary>A saved place can be on a screen that is gone. The middle of the bar has to be visible.</summary>
    private bool IsReachable(PixelPoint position)
    {
        var area = OwnWindows.GetArea(handle);
        return OwnWindows.IsOnScreen(new PixelPoint(position.X + area.Width / 2, position.Y + area.Height / 2));
    }

    private PixelPoint GetPosition()
    {
        var area = OwnWindows.GetArea(handle);
        return new PixelPoint(area.X, area.Y);
    }

    private void ToggleCompact()
    {
        var before = OwnWindows.GetArea(handle);
        isCompact = !isCompact;
        ApplySize();
        UpdateLayoutForState();
        UpdateLayout();
        // The bottom centre stays in its place.
        var after = OwnWindows.GetArea(handle);
        OwnWindows.MoveTo(handle, new PixelPoint(before.X + (before.Width - after.Width) / 2, before.Bottom - after.Height));
    }

    private void ApplySize()
    {
        var size = isCompact ? CompactSize : FullSize;
        Width = size.Width;
        Height = size.Height;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.State) or nameof(MainViewModel.StepCount) or nameof(MainViewModel.Countdown))
        {
            UpdateLayoutForState();
        }
    }

    private void UpdateLayoutForState()
    {
        var state = viewModel.State;
        var isPaused = state == RecordingState.Paused;
        var isCountdown = state == RecordingState.Countdown;
        Show(Full, !isCompact);
        Show(Compact, isCompact);
        Show(Countdown, isCountdown);
        Show(Paused, isPaused);
        Show(Recording, !isCountdown && !isPaused);
        Show(CompactCancel, isCountdown);
        Show(CompactResume, isPaused);
        Show(CompactStop, !isCountdown && !isPaused);
        CompactText.Text = (isCountdown ? viewModel.Countdown : viewModel.StepCount).ToString();
        CompactRing.Stroke = (Brush)FindResource(isPaused ? "HalteLeegBrush" : "KlikOpDonkerBrush");
        // The button carries the meaning for a screen reader, the number only the count.
        System.Windows.Automation.AutomationProperties.SetName(
            CompactText, isPaused ? "Gepauzeerd" : isCountdown ? $"Opname begint over {viewModel.Countdown}" : $"Stap {viewModel.StepCount}");
    }

    private static void Show(UIElement element, bool isVisible) =>
        element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
}
