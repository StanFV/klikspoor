using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Klikspoor.Core.Editing;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;
using Klikspoor.Export;

namespace Klikspoor.App.ViewModels;

public enum EditorTool
{
    Select,
    Arrow,
    Frame,
    Text,
    Number,
    Blur,
    Zoom,
}

public sealed partial class EditorViewModel : ObservableObject
{
    private const double ThumbnailRing = 24;
    private static readonly PixelSize ThumbnailSize = new(152, 104);

    private readonly GuideStore store;
    private readonly GuideHistory history;
    private readonly HashSet<string> knownImages;
    private readonly Dictionary<Guid, PixelRect> lastZoom = [];
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool isSynchronizing;
    private bool isRenderingThumbnails;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DuplicateStepCommand), nameof(DeleteStepCommand))]
    private StepItem? selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditImage))]
    [NotifyCanExecuteChangedFor(nameof(ZoomOnClickCommand))]
    private BitmapSource? image;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hint))]
    private EditorTool tool;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    private string saveStatus = "automatisch opgeslagen";

    [ObservableProperty]
    private string imageError = "";

    private ShapeId? selection;

    public EditorViewModel(Guide guide, GuideStore store, RenderPalette palette)
    {
        this.store = store;
        Palette = palette;
        history = new GuideHistory(guide);
        knownImages = guide.Steps.Select(s => s.ImageFileName).ToHashSet();
        saveTimer.Tick += (_, _) => Save();
        Synchronize(guide.Steps.FirstOrDefault()?.Id);
    }

    /// <summary>Raised when the image area has to be drawn again.</summary>
    public event Action? RedrawRequested;

    /// <summary>Raised when the user should type the text of a new annotation.</summary>
    public event Action? TextFocusRequested;

    /// <summary>Asks to record more. True means several steps and false one screenshot.</summary>
    public event Action<bool>? RecordRequested;

    /// <summary>Asks the user a question. The window fills this in.</summary>
    public Func<string, string, string, bool> Confirm { get; set; } = (_, _, _) => false;

    public RenderPalette Palette { get; }

    public ObservableCollection<StepItem> Steps { get; } = [];

    public Guide Guide => history.Current;

    public Step? Step => SelectedItem?.Step;

    public bool HasStep => Step is not null;

    public bool CanEditImage => Image is not null;

    public PixelSize ImageSize => Image is null ? default : new PixelSize(Image.PixelWidth, Image.PixelHeight);

    public bool HasUnsavedChanges { get; private set; }

    public string Subtitle => $"{(Guide.Steps.Count == 1 ? "1 stap" : $"{Guide.Steps.Count} stappen")}, {SaveStatus}";

    public string StepHeading => Step is { } step ? $"Stap {step.Order}" : "Geen stap gekozen";

    public string GuideTitle
    {
        get => Guide.Title;
        set => EditText(Guide.Title, value, "titel", v => Guide.Title = v);
    }

    public string Introduction
    {
        get => Guide.Introduction;
        set => EditText(Guide.Introduction, value, "inleiding", v => Guide.Introduction = v);
    }

    public string StepTitle
    {
        get => Step?.Title ?? "";
        set => EditStepText(StepTitle, value, "staptitel", (s, v) => s.Title = v);
    }

    public string StepDescription
    {
        get => Step?.Description ?? "";
        set => EditStepText(StepDescription, value, "toelichting", (s, v) => s.Description = v);
    }

    /// <summary>What to do on the image now.</summary>
    public string Hint => (Tool, Selection?.Kind) switch
    {
        _ when Image is null => "",
        (EditorTool.Arrow, _) => "Sleep van het begin van de pijl naar de punt.",
        (EditorTool.Frame, _) => "Sleep een kader over de afbeelding.",
        (EditorTool.Text, _) => "Klik waar de tekst moet komen.",
        (EditorTool.Number, _) => "Klik waar het nummer moet komen.",
        (EditorTool.Blur, _) => "Sleep over wat niemand mag zien.",
        (EditorTool.Zoom, _) when !HasZoom => "Sleep over het deel dat in de export te zien moet zijn.",
        (EditorTool.Zoom, _) or (_, ShapeKind.Zoom) => "Sleep het kader om te bepalen wat in de export te zien is.",
        (_, not null) => "Sleep om te verplaatsen. Met de blokjes maak je het groter of kleiner.",
        _ => "Klik op een markering om die aan te passen.",
    };

    public ShapeId? Selection
    {
        get => selection;
        set
        {
            if (selection != value)
            {
                selection = value;
                NotifySelection();
                OnPropertyChanged(nameof(Hint));
                RedrawRequested?.Invoke();
            }
        }
    }

    public bool IsMarkerVisible
    {
        get => Marker is { IsVisible: true };
        set
        {
            if (Step is { } step && Image is not null && value != IsMarkerVisible)
            {
                var marker = Marker ?? StepShapes.CreateMarker(step, new PixelPoint(ImageSize.Width / 2, ImageSize.Height / 2), null);
                history.Record();
                step.Marker = marker with { IsVisible = value };
                Selection = value ? new ShapeId(ShapeKind.Marker) : null;
                NotifyChanged();
            }
        }
    }

    public MarkerShape MarkerShape
    {
        get => Marker?.Shape ?? MarkerShape.Ring;
        set
        {
            if (Step is { } step && Marker is { } marker && value != marker.Shape)
            {
                history.Record();
                step.Marker = marker with { Shape = value };
                NotifyChanged();
            }
        }
    }

    public bool HasMarkerSpace => Marker is { IsVisible: true, Shape: MarkerShape.Frame };

    /// <summary>The room between the element and the outside of the frame, at 100% scaling.</summary>
    public double MarkerSpace
    {
        get => Marker?.Space ?? ClickMarker.StandardSpace;
        set
        {
            var space = (int)Math.Round(value);
            if (Step is { } step && Marker is { } marker && space != marker.Space)
            {
                history.Record($"ruimte {step.Id}");
                step.Marker = marker with { Space = space };
                NotifyChanged();
            }
        }
    }

    public string MarkerSpaceText => $"{Marker?.Space ?? ClickMarker.StandardSpace} px";

    private ClickMarker? Marker => Step is { } step && Image is not null ? StepShapes.GetMarker(step, ImageSize) : null;

    public Annotation? SelectedAnnotation =>
        Selection is { Kind: ShapeKind.Annotation } id && Step is { } step && id.Index < step.Annotations.Count ? step.Annotations[id.Index] : null;

    public bool HasSelection => Selection is not null;

    /// <summary>The marker and the zoom have their own place in the panel.</summary>
    public bool HasSelectedAnnotation => SelectedAnnotation is not null;

    public string SelectionName => Selection?.Kind switch
    {
        ShapeKind.Annotation => SelectedAnnotation?.Type switch
        {
            AnnotationType.Arrow => "Pijl",
            AnnotationType.Frame => "Kader",
            AnnotationType.Text => "Tekst",
            AnnotationType.Number => "Nummer",
            _ => "Blur",
        },
        _ => "",
    };

    public bool HasText => SelectedAnnotation is { Type: AnnotationType.Text or AnnotationType.Number };

    public string SelectedText
    {
        get => SelectedAnnotation?.Text ?? "";
        set
        {
            var text = value.Replace("\r\n", "\n");
            if (SelectedAnnotation is { } annotation && annotation.Text != text)
            {
                history.Record($"tekst {Step!.Id} {Selection!.Value.Index}");
                annotation.Text = text;
                FitText(annotation);
                NotifyChanged();
            }
        }
    }

    /// <summary>Remembers the frame during this session, so turning the zoom off and on again loses nothing.</summary>
    public bool IsZoomed
    {
        get => HasZoom;
        set
        {
            if (Step is not { } step || Image is null || value == HasZoom)
            {
                return;
            }

            if (!value)
            {
                RemoveZoom();
            }
            else if (lastZoom.TryGetValue(step.Id, out var zoom))
            {
                history.Record();
                step.ZoomFrame = zoom;
                Selection = new ShapeId(ShapeKind.Zoom);
                NotifyChanged();
            }
            else
            {
                ZoomOnClick();
            }
        }
    }

    public bool HasZoom => Step?.ZoomFrame is not null;

    public bool HasBlur => Step?.Annotations.Any(a => a.Type == AnnotationType.Blur) == true;

    /// <summary>Changes a shape while the user drags it. The first change of a drag records the undo step.</summary>
    public void SetShape(ShapeId id, Shape shape, bool isFirstChange)
    {
        if (Step is not { } step)
        {
            return;
        }

        if (isFirstChange)
        {
            history.Record();
        }

        StepShapes.Set(step, id, shape, ImageSize);
        if (id.Kind == ShapeKind.Annotation)
        {
            FitText(step.Annotations[id.Index]);
        }

        NotifyChanged();
    }

    /// <summary>Adds what belongs to the active tool and selects it.</summary>
    public void AddShape(PixelPoint position)
    {
        if (Step is not { } step || Image is null || Tool == EditorTool.Select)
        {
            return;
        }

        history.Record();
        if (Tool == EditorTool.Zoom)
        {
            step.ZoomFrame = new PixelRect(position.X, position.Y, 1, 1);
            Selection = new ShapeId(ShapeKind.Zoom);
        }
        else
        {
            var annotation = CreateAnnotation(step, position);
            step.Annotations.Add(annotation);
            Selection = new ShapeId(ShapeKind.Annotation, step.Annotations.Count - 1);
        }

        var needsText = Tool == EditorTool.Text;
        Tool = EditorTool.Select;
        NotifyChanged();
        if (needsText)
        {
            TextFocusRequested?.Invoke();
        }
    }

    public void MoveSelection(int dx, int dy)
    {
        if (Step is { } step && Selection is { } id && StepShapes.Get(step, id, ImageSize) is { } shape)
        {
            history.Record($"schuif {step.Id} {id}");
            StepShapes.Set(step, id, StepShapes.Move(step, id, shape, dx, dy, ImageSize), ImageSize);
            NotifyChanged();
        }
    }

    public void MoveStep(StepItem item, int newIndex)
    {
        var index = Steps.IndexOf(item);
        newIndex = Math.Clamp(newIndex, 0, Steps.Count - 1);
        if (index < 0 || index == newIndex)
        {
            return;
        }

        history.Record();
        Guide.Steps.RemoveAt(index);
        Guide.Steps.Insert(newIndex, item.Step);
        Synchronize(item.Step.Id);
        NotifyChanged();
    }

    [RelayCommand]
    private void DeleteSelection()
    {
        if (Step is not { } step || Selection is not { } id)
        {
            return;
        }

        history.Record();
        switch (id.Kind)
        {
            case ShapeKind.Marker:
                step.Marker = Marker! with { IsVisible = false };
                break;
            case ShapeKind.Zoom:
                RememberZoom(step);
                step.ZoomFrame = null;
                break;
            default:
                step.Annotations.RemoveAt(id.Index);
                break;
        }

        Selection = null;
        NotifyChanged();
    }

    [RelayCommand(CanExecute = nameof(CanEditImage))]
    private void ZoomOnClick()
    {
        if (Step is not { } step)
        {
            return;
        }

        var centre = Marker?.Centre ?? new PixelPoint(ImageSize.Width / 2, ImageSize.Height / 2);
        history.Record();
        step.ZoomFrame = StepShapes.CreateZoomAround(centre, ImageSize);
        Selection = new ShapeId(ShapeKind.Zoom);
        NotifyChanged();
    }

    private void RemoveZoom()
    {
        if (Step is { ZoomFrame: not null } step)
        {
            history.Record();
            RememberZoom(step);
            step.ZoomFrame = null;
            Selection = null;
            NotifyChanged();
        }
    }

    private void RememberZoom(Step step)
    {
        if (step.ZoomFrame is { } zoom)
        {
            lastZoom[step.Id] = zoom;
        }
    }

    [RelayCommand]
    private void RecordSteps() => RecordRequested?.Invoke(true);

    [RelayCommand]
    private void AddStep() => RecordRequested?.Invoke(false);

    /// <summary>Puts recorded steps at the end of the line.</summary>
    public void AddSteps(IReadOnlyList<Step> steps)
    {
        if (steps.Count == 0)
        {
            return;
        }

        history.Record();
        knownImages.UnionWith(steps.Select(s => s.ImageFileName));
        Guide.Steps.AddRange(steps);
        Synchronize(steps[0].Id);
        NotifyChanged();
    }

    [RelayCommand]
    private void ApplyBlurPermanently()
    {
        if (Step is not { } step || Image is null || !HasBlur || !Confirm(
            "Blur definitief toepassen",
            "De originele afbeelding van deze stap wordt overschreven. Wat onder de blur staat, is daarna niet meer terug te halen. Ook eerdere wijzigingen kun je dan niet meer ongedaan maken.",
            "Blur toepassen"))
        {
            return;
        }

        try
        {
            var blurred = BlurFilter.Apply(Image, step);
            store.SaveImage(Guide.Id, step.ImageFileName, stream =>
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(blurred));
                encoder.Save(stream);
            });
            step.Annotations.RemoveAll(a => a.Type == AnnotationType.Blur);
            history.Clear();
            Selection = null;
            Image = blurred;
            NotifyChanged();
            Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ImageError = "De blur is niet toegepast, omdat de afbeelding niet kon worden opgeslagen.";
        }
    }

    [RelayCommand(CanExecute = nameof(HasStep))]
    private void DuplicateStep()
    {
        if (Step is not { } step)
        {
            return;
        }

        var copy = GuideHistory.Copy(step);
        copy.Id = Guid.NewGuid();
        copy.ImageFileName = $"{copy.Id}.png";
        try
        {
            // Its own file, so a permanent blur on one step never changes the other.
            store.CopyImage(Guide.Id, step.ImageFileName, copy.ImageFileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ImageError = "De stap kon niet worden gedupliceerd.";
            return;
        }

        knownImages.Add(copy.ImageFileName);
        history.Record();
        Guide.Steps.Insert(Guide.Steps.IndexOf(step) + 1, copy);
        Synchronize(copy.Id);
        NotifyChanged();
    }

    [RelayCommand(CanExecute = nameof(HasStep))]
    private void DeleteStep()
    {
        if (Step is not { } step)
        {
            return;
        }

        // The image stays until the editor closes, so the user can undo this.
        history.Record();
        var index = Guide.Steps.IndexOf(step);
        Guide.Steps.RemoveAt(index);
        Synchronize(Guide.Steps.ElementAtOrDefault(Math.Min(index, Guide.Steps.Count - 1))?.Id);
        NotifyChanged();
    }

    private bool CanUndo => history.CanUndo;

    private bool CanRedo => history.CanRedo;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Restore(history.Undo);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Restore(history.Redo);

    /// <summary>Exports what is on the screen now, also when it has not been saved yet.</summary>
    public ExportViewModel CreateExport(ExportStyle style, SettingsViewModel settings, TemplateStore templates) =>
        new(GuideHistory.Copy(Guide), Guide.Steps.FindIndex(s => s.Id == Step?.Id), store, style, settings, templates);

    /// <summary>Saves at once and says whether that worked.</summary>
    public bool Save()
    {
        saveTimer.Stop();
        if (!HasUnsavedChanges)
        {
            return true;
        }

        try
        {
            store.Save(Guide);
            HasUnsavedChanges = false;
            SaveStatus = "automatisch opgeslagen";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveStatus = "opslaan lukt niet, is de schijf vol?";
            saveTimer.Interval = TimeSpan.FromSeconds(5);
            saveTimer.Start();
            return false;
        }
    }

    /// <summary>Removes the images of deleted steps. Undo is no longer possible after this.</summary>
    public void CleanUp()
    {
        saveTimer.Stop();
        if (HasUnsavedChanges)
        {
            return;
        }

        foreach (var name in knownImages.Except(Guide.Steps.Select(s => s.ImageFileName)))
        {
            try
            {
                store.DeleteImage(Guide.Id, name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The guide itself is complete, so this must not stop the editor from closing.
            }
        }
    }

    partial void OnSelectedItemChanged(StepItem? value)
    {
        if (!isSynchronizing)
        {
            UpdateLine();
            _ = ShowStepAsync();
        }
    }

    partial void OnToolChanged(EditorTool value)
    {
        if (value != EditorTool.Select)
        {
            // The zoom tool works on the frame that is already there.
            Selection = value == EditorTool.Zoom && HasZoom ? new ShapeId(ShapeKind.Zoom) : null;
        }
    }

    private async Task ShowStepAsync()
    {
        Selection = null;
        Image = null;
        ImageError = "";
        NotifyAll();
        RedrawRequested?.Invoke();
        if (Step is not { } step)
        {
            return;
        }

        BitmapSource? loaded = null;
        try
        {
            var path = store.GetImagePath(Guide.Id, step.ImageFileName);
            loaded = await Task.Run(() => StepRenderer.LoadImage(path));
        }
        catch (Exception ex) when (IsImageError(ex))
        {
        }

        // The user may have moved on to another step in the meantime.
        if (Step?.Id == step.Id)
        {
            Image = loaded;
            ImageError = loaded is null ? "De afbeelding van deze stap kan niet worden geopend." : "";
            NotifyAll();
            RedrawRequested?.Invoke();
        }
    }

    private Annotation CreateAnnotation(Step step, PixelPoint position)
    {
        var unit = step.Scale;
        var annotation = new Annotation { Position = position, Size = new PixelSize(1, 1) };
        switch (Tool)
        {
            case EditorTool.Arrow:
                annotation.Type = AnnotationType.Arrow;
                break;
            case EditorTool.Frame:
                annotation.Type = AnnotationType.Frame;
                break;
            case EditorTool.Blur:
                annotation.Type = AnnotationType.Blur;
                break;
            case EditorTool.Number:
                var size = (int)(40 * unit);
                annotation.Type = AnnotationType.Number;
                annotation.Text = (step.Annotations.Count(a => a.Type == AnnotationType.Number) + 1).ToString();
                annotation.Size = new PixelSize(size, size);
                annotation.Position = Place(position.X - size / 2, position.Y - size / 2, annotation.Size);
                break;
            default:
                annotation.Type = AnnotationType.Text;
                annotation.Text = "Tekst";
                annotation.Size = new PixelSize(1, (int)(36 * unit));
                FitText(annotation);
                annotation.Position = Place(position.X, position.Y - annotation.Size.Height / 2, annotation.Size);
                break;
        }

        return annotation;
    }

    private PixelPoint Place(int x, int y, PixelSize size) => new(
        Math.Clamp(x, 0, Math.Max(0, ImageSize.Width - size.Width)), Math.Clamp(y, 0, Math.Max(0, ImageSize.Height - size.Height)));

    private void FitText(Annotation annotation)
    {
        if (annotation.Type == AnnotationType.Text)
        {
            StepRenderer.UpdateTextWidth(annotation, Palette.Font);
        }
    }

    private void Restore(Action restore)
    {
        var selected = Step?.Id;
        restore();
        Synchronize(selected);
        if (Selection is { } id && (Step is not { } step || StepShapes.Get(step, id, ImageSize) is null))
        {
            Selection = null;
        }

        NotifyChanged();
    }

    /// <summary>Brings the list in line with the guide, without losing thumbnails or the selected step.</summary>
    private void Synchronize(Guid? selectedId)
    {
        var before = Step?.Id;
        isSynchronizing = true;
        try
        {
            for (var i = 0; i < Guide.Steps.Count; i++)
            {
                var step = Guide.Steps[i];
                step.Order = i + 1;
                var item = Steps.FirstOrDefault(s => s.Step.Id == step.Id);
                if (item is null)
                {
                    Steps.Insert(i, new StepItem(step));
                }
                else
                {
                    var index = Steps.IndexOf(item);
                    if (index != i)
                    {
                        Steps.Move(index, i);
                    }

                    item.Update(step);
                }
            }

            while (Steps.Count > Guide.Steps.Count)
            {
                Steps.RemoveAt(Steps.Count - 1);
            }

            SelectedItem = Steps.FirstOrDefault(s => s.Step.Id == selectedId) ?? Steps.FirstOrDefault();
            UpdateLine();
        }
        finally
        {
            isSynchronizing = false;
        }

        if (Step?.Id != before)
        {
            _ = ShowStepAsync();
        }

        _ = RenderThumbnailsAsync();
    }

    /// <summary>Everything before the chosen step has been passed.</summary>
    private void UpdateLine()
    {
        var active = SelectedItem is null ? -1 : Steps.IndexOf(SelectedItem);
        for (var i = 0; i < Steps.Count; i++)
        {
            Steps[i].State = i < active ? StopState.Passed : i == active ? StopState.Active : StopState.Ahead;
            Steps[i].IsFirst = i == 0;
            Steps[i].IsLast = i == Steps.Count - 1;
        }
    }

    private void EditStepText(string current, string value, string key, Action<Step, string> set)
    {
        if (Step is { } step)
        {
            EditText(current, value, $"{key} {step.Id}", v => set(step, v));
        }
    }

    private void EditText(string current, string value, string key, Action<string> set)
    {
        if (current != value)
        {
            history.Record(key);
            set(value);
            NotifyChanged();
        }
    }

    private void NotifyChanged()
    {
        HasUnsavedChanges = true;
        SaveStatus = "bezig met opslaan";
        saveTimer.Stop();
        saveTimer.Interval = TimeSpan.FromMilliseconds(600);
        saveTimer.Start();
        SelectedItem?.Update(SelectedItem.Step);
        NotifyAll();
        RedrawRequested?.Invoke();
        _ = RenderThumbnailsAsync();
    }

    private void NotifyAll()
    {
        foreach (var name in new[]
        {
            nameof(Step), nameof(HasStep), nameof(GuideTitle), nameof(Introduction), nameof(StepTitle), nameof(StepDescription),
            nameof(StepHeading), nameof(Subtitle), nameof(Hint), nameof(IsMarkerVisible), nameof(MarkerShape), nameof(HasMarkerSpace), nameof(MarkerSpace), nameof(MarkerSpaceText), nameof(IsZoomed), nameof(HasZoom), nameof(HasBlur),
        })
        {
            OnPropertyChanged(name);
        }

        NotifySelection();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private void NotifySelection()
    {
        foreach (var name in new[]
        {
            nameof(Selection), nameof(HasSelection), nameof(HasSelectedAnnotation), nameof(SelectionName), nameof(HasText), nameof(SelectedText),
        })
        {
            OnPropertyChanged(name);
        }
    }

    private async Task RenderThumbnailsAsync()
    {
        if (isRenderingThumbnails)
        {
            return;
        }

        isRenderingThumbnails = true;
        try
        {
            // Lets a drag or quick typing finish a little first.
            await Task.Delay(120);
            while (Steps.FirstOrDefault(s => s.RenderedState != GetState(s)) is { } item)
            {
                var state = GetState(item);
                var step = GuideHistory.Copy(item.Step);
                var loaded = item == SelectedItem ? Image : null;
                var path = store.GetImagePath(Guide.Id, step.ImageFileName);
                try
                {
                    item.Thumbnail = await Task.Run(() =>
                        StepRenderer.RenderThumbnail(loaded ?? StepRenderer.LoadImage(path), step, Palette, ThumbnailSize, ThumbnailRing));
                }
                catch (Exception ex) when (IsImageError(ex))
                {
                    item.Thumbnail = null;
                }

                item.RenderedState = state;
            }
        }
        finally
        {
            isRenderingThumbnails = false;
        }
    }

    private static string GetState(StepItem item) => JsonSerializer.Serialize(
        new { item.Step.ImageFileName, item.Step.Marker, Blurs = BlurFilter.GetAreas(item.Step) });

    private static bool IsImageError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or InvalidOperationException;
}
