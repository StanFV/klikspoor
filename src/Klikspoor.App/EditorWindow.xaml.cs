using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Klikspoor.App.ViewModels;
using Klikspoor.Core.Storage;
using Klikspoor.Export;

namespace Klikspoor.App;

public partial class EditorWindow : Window
{
    private const double ScrollZone = 32;
    private const double PanelWidth = 1200;
    private const double StepsWidth = 296;
    private const double PropertiesWidth = 320;
    private const double ToolsMargin = 28;

    private readonly EditorViewModel editor;
    private readonly ExportStyle exportStyle;
    private readonly SettingsViewModel settings;
    private readonly TemplateStore templates;
    private readonly double toolNamesWidth;
    private Point? dragStart;

    public EditorWindow(EditorViewModel editor, ExportStyle exportStyle, SettingsViewModel settings, TemplateStore templates)
    {
        this.editor = editor;
        this.exportStyle = exportStyle;
        this.settings = settings;
        this.templates = templates;
        InitializeComponent();
        Tools.Tag = "names";
        Tools.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        toolNamesWidth = Tools.DesiredSize.Width;
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        editor.Confirm = (heading, message, action) => ConfirmDialog.Ask(this, heading, message, action);
        editor.TextFocusRequested += () => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            AnnotationText.Focus();
            AnnotationText.SelectAll();
        });
        DataContext = editor;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var command = (Keyboard.Modifiers, e.Key) switch
        {
            (ModifierKeys.Control, Key.Z) => editor.UndoCommand,
            (ModifierKeys.Control, Key.Y) or (ModifierKeys.Control | ModifierKeys.Shift, Key.Z) => editor.RedoCommand,
            _ => null,
        };
        if (command is not null)
        {
            e.Handled = true;
            if (command.CanExecute(null) && Mouse.LeftButton == MouseButtonState.Released)
            {
                command.Execute(null);
            }
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!editor.Save() && !ConfirmDialog.Ask(
            this, "Wijzigingen niet opgeslagen", "Je laatste wijzigingen zijn niet opgeslagen. Is de schijf vol?", "Toch sluiten"))
        {
            e.Cancel = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        editor.CleanUp();
        base.OnClosed(e);
    }

    private void OnExport(object sender, RoutedEventArgs e) =>
        new ExportWindow(editor.CreateExport(exportStyle, settings, templates)) { Owner = this }.ShowDialog();

    private void OnBack(object sender, RoutedEventArgs e) => Close();

    /// <summary>Smaller windows keep room for the image: first the properties and then the tool names give way.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var isNarrow = ActualWidth < PanelWidth;
        PropertiesButton.Visibility = isNarrow ? Visibility.Visible : Visibility.Collapsed;
        PropertiesColumn.Width = new GridLength(isNarrow ? 0 : PropertiesWidth);
        Grid.SetColumn(Properties, isNarrow ? 1 : 2);
        Properties.HorizontalAlignment = isNarrow ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        Properties.Visibility = !isNarrow || PropertiesButton.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        // The names stay as long as all tools fit beside each other, also just before the properties give way.
        var room = ActualWidth - StepsWidth - PropertiesColumn.Width.Value - ToolsMargin;
        Tools.Tag = room < toolNamesWidth ? "icons" : "names";
    }

    private void OnPropertiesToggled(object sender, RoutedEventArgs e) =>
        Properties.Visibility = PropertiesButton.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void OnTitleOpened(object sender, EventArgs e) => TitleBox.Focus();

    private void OnStepSelected(object sender, SelectionChangedEventArgs e)
    {
        if (StepList.SelectedItem is { } item)
        {
            StepList.ScrollIntoView(item);
        }
    }

    private void OnStepKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (editor.SelectedItem is not { } item)
        {
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Alt && key is (Key.Up or Key.Down))
        {
            editor.MoveStep(item, StepList.Items.IndexOf(item) + (key == Key.Up ? -1 : 1));
            FocusSelectedStep();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.None && key == Key.Delete)
        {
            editor.DeleteStepCommand.Execute(null);
            FocusSelectedStep();
            e.Handled = true;
        }
    }

    private void FocusSelectedStep() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (StepList.SelectedItem is { } item)
        {
            (StepList.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem)?.Focus();
        }
    });

    private void OnStepMouseDown(object sender, MouseButtonEventArgs e) =>
        dragStart = FindItem(e.OriginalSource) is null ? null : e.GetPosition(StepList);

    private void OnStepMouseMove(object sender, MouseEventArgs e)
    {
        if (dragStart is not { } start || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var distance = e.GetPosition(StepList) - start;
        if (Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance
            && Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance)
        {
            return;
        }

        dragStart = null;
        if (editor.SelectedItem is { } item)
        {
            DragDrop.DoDragDrop(StepList, new DataObject(typeof(StepItem), item), DragDropEffects.Move);
            ShowDropPlace(null, false);
        }
    }

    private void OnStepDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!e.Data.GetDataPresent(typeof(StepItem)))
        {
            return;
        }

        e.Effects = DragDropEffects.Move;
        var (target, after) = FindDropPlace(e);
        ShowDropPlace(target, after);

        var y = e.GetPosition(StepScroll).Y;
        if (y < ScrollZone)
        {
            StepScroll.LineUp();
        }
        else if (y > StepScroll.ActualHeight - ScrollZone)
        {
            StepScroll.LineDown();
        }
    }

    private void OnStepDragLeave(object sender, DragEventArgs e) => ShowDropPlace(null, false);

    private void OnStepDrop(object sender, DragEventArgs e)
    {
        var (target, after) = FindDropPlace(e);
        ShowDropPlace(null, false);
        if (e.Data.GetData(typeof(StepItem)) is not StepItem item || target is null || target == item)
        {
            return;
        }

        var from = editor.Steps.IndexOf(item);
        var to = editor.Steps.IndexOf(target) + (after ? 1 : 0);
        editor.MoveStep(item, from < to ? to - 1 : to);
        e.Handled = true;
    }

    private (StepItem? Target, bool After) FindDropPlace(DragEventArgs e)
    {
        if (FindItem(e.OriginalSource) is { DataContext: StepItem target } container)
        {
            return (target, e.GetPosition(container).Y > container.ActualHeight / 2);
        }

        return (editor.Steps.LastOrDefault(), true);
    }

    private void ShowDropPlace(StepItem? target, bool after)
    {
        foreach (var step in editor.Steps)
        {
            step.IsDropBefore = step == target && !after;
            step.IsDropAfter = step == target && after;
        }
    }

    private static ListBoxItem? FindItem(object source)
    {
        var element = source as DependencyObject;
        while (element is not null and not ListBoxItem)
        {
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return element as ListBoxItem;
    }
}
