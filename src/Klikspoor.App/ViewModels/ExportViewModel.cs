using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;
using Klikspoor.Export;

namespace Klikspoor.App.ViewModels;

public enum ExportFormat
{
    Pdf,
    Word,
    Html,
    Images,
}

/// <param name="Template">Null for the style of Klikspoor itself.</param>
public sealed record TemplateChoice(ExportTemplate? Template)
{
    public override string ToString() => Template?.Name ?? "Klikspoor";
}

public sealed partial class ExportViewModel : ObservableObject
{
    private readonly Guide guide;
    private readonly int stepIndex;
    private readonly GuideStore store;
    private readonly ExportStyle style;
    private readonly SettingsViewModel settings;
    private readonly TemplateStore templates;
    private readonly CancellationTokenSource cancellation = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPages))]
    private ExportFormat format;

    [ObservableProperty]
    private IReadOnlyList<TemplateChoice> choices = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOwnTemplate))]
    private TemplateChoice? choice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(CopyGuideCommand), nameof(CopyStepCommand))]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string status = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus), nameof(HasFailure))]
    private string failure = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    private string? resultPath;

    public ExportViewModel(Guide guide, int stepIndex, GuideStore store, ExportStyle style, SettingsViewModel settings, TemplateStore templates)
    {
        (this.guide, this.stepIndex, this.store, this.style, this.settings, this.templates) = (guide, stepIndex, store, style, settings, templates);
        LoadTemplates(settings.Current.TemplateId);
    }

    public bool IsOwnTemplate => Choice?.Template is not null;

    /// <summary>Separate images have no cover and no footer.</summary>
    public bool HasPages => Format != ExportFormat.Images;

    public bool ShowsCover
    {
        get => settings.Current.ShowsCover;
        set
        {
            settings.SaveCover(value);
            OnPropertyChanged();
        }
    }

    public bool MissesTitle => guide.Title.Trim().Length == 0;

    public bool ShowsCredit
    {
        get => settings.Current.ShowsCredit;
        set
        {
            settings.SaveCredit(value);
            OnPropertyChanged();
        }
    }

    private bool CanExport => IsIdle && !MissesTitle;

    public bool IsIdle => !IsBusy;

    public bool HasResult => ResultPath is not null;

    public bool HasStatus => Status.Length > 0 && !HasFailure;

    public bool HasFailure => Failure.Length > 0;

    /// <summary>Asks where to save. Gets a suggested name and returns null when the user cancels.</summary>
    public Func<ExportFormat, string, string?> ChoosePath { get; set; } = (_, _) => null;

    /// <summary>Puts data on the clipboard and says whether that worked.</summary>
    public Func<byte[], string, bool> CopyHtml { get; set; } = (_, _) => false;

    public Func<BitmapSource, bool> CopyImage { get; set; } = _ => false;

    public void Cancel() => cancellation.Cancel();

    public TemplateViewModel CreateTemplateEditor(bool isNew) => new(templates, style, isNew ? null : Choice?.Template);

    /// <summary>After making, changing or deleting a template.</summary>
    public void ReloadTemplates(ExportTemplate? selected)
    {
        LoadTemplates(selected?.Id);
        settings.SaveTemplate(Choice?.Template?.Id);
    }

    partial void OnChoiceChanged(TemplateChoice? value)
    {
        if (value is not null)
        {
            settings.SaveTemplate(value.Template?.Id);
        }
    }

    private void LoadTemplates(Guid? selected)
    {
        IReadOnlyList<ExportTemplate> own = [];
        try
        {
            own = templates.List();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Failure = "Je eigen sjablonen kunnen niet worden gelezen.";
        }

        Choices = own.Select(t => new TemplateChoice(t)).Prepend(new TemplateChoice(null)).ToList();
        Choice = Choices.FirstOrDefault(c => c.Template is not null && c.Template.Id == selected) ?? Choices[0];
    }

    /// <summary>Reads the font and the logo, so not on the interface thread.</summary>
    /// <returns>The style and whether the font of the template is missing.</returns>
    private (ExportStyle Style, bool MissesFont) CreateStyle(ExportTemplate? template, bool showsCredit, bool showsCover)
    {
        var look = style with { ShowsCredit = showsCredit, ShowsCover = showsCover };
        if (template is null)
        {
            return (look, false);
        }

        var font = template.Font is null ? null : ExportFont.Find(template.Font);
        return (look.Apply(template, font, templates.LoadLogo(template.Id)), template.Font is not null && font is null);
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        var (chosen, template, credit, cover) = (Format, Choice?.Template, ShowsCredit, ShowsCover);
        if (ChoosePath(chosen, FileNames.FromTitle(guide.Title)) is not { } path)
        {
            return;
        }

        await RunAsync(async progress =>
        {
            var missesFont = false;
            ResultPath = await Task.Run(() =>
            {
                (var look, missesFont) = CreateStyle(template, credit, cover);
                var document = ExportDocument.Create(guide, store, look, progress, cancellation.Token);
                switch (chosen)
                {
                    case ExportFormat.Pdf:
                        PdfExporter.Save(document, path);
                        return path;
                    case ExportFormat.Word:
                        WordExporter.Save(document, path);
                        return path;
                    case ExportFormat.Html:
                        HtmlExporter.Save(document, path);
                        return path;
                    default:
                        return PngExporter.Save(document, path);
                }
            });
            var message = chosen switch
            {
                ExportFormat.Pdf => "Je PDF is klaar.",
                ExportFormat.Word => "Je Word-document is klaar.",
                ExportFormat.Html => "Je HTML-bestand is klaar.",
                _ => "Je map met afbeeldingen is klaar.",
            };
            return missesFont ? $"{message} {template!.Font} staat niet op deze pc, dus de tekst staat in {ExportFont.StandardName}." : message;
        }, "Opslaan lukt niet. Staat het bestand nog open, of mag je niet in deze map opslaan?");
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CopyGuideAsync() => RunAsync(async progress =>
    {
        var template = Choice?.Template;
        var (html, text) = await Task.Run(() =>
        {
            var look = CreateStyle(template, showsCredit: false, showsCover: false).Style;
            var document = ExportDocument.Create(guide, store, look, progress, cancellation.Token);
            return (HtmlExporter.CreateClipboardData(document), HtmlExporter.CreatePlainText(document));
        });
        return CopyHtml(html, text) ? "Je handleiding is gekopieerd. Plak met Ctrl + V." : null;
    }, ReadError);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CopyStepAsync() => RunAsync(async _ =>
    {
        var template = Choice?.Template;
        var step = guide.Steps[Math.Max(0, stepIndex)];
        var image = await Task.Run(() =>
        {
            var look = CreateStyle(template, showsCredit: false, showsCover: false).Style;
            var original = StepRenderer.LoadImage(store.GetImagePath(guide.Id, step.ImageFileName));
            return StepRenderer.Render(original, ExportDocument.FitTexts(step, look), look.Palette, original.PixelWidth);
        });
        return CopyImage(image) ? "De afbeelding is gekopieerd. Plak met Ctrl + V." : null;
    }, ReadError);

    private const string ClipboardError = "Kopiëren lukt niet. Een ander programma gebruikt het klembord. Probeer het opnieuw.";
    private const string ReadError = "Niet alle afbeeldingen kunnen worden gelezen.";

    private async Task RunAsync(Func<IProgress<int>, Task<string?>> action, string error)
    {
        IsBusy = true;
        ResultPath = null;
        Failure = "";
        Status = "Bezig met voorbereiden";
        var isDone = false;
        var progress = new Progress<int>(count =>
        {
            if (!isDone)
            {
                Status = $"Stap {count} van {guide.Steps.Count} is verwerkt";
            }
        });
        try
        {
            var message = await action(progress);
            isDone = true;
            Status = message ?? "";
            // Without a message, another program held the clipboard.
            Failure = message is null ? ClipboardError : "";
        }
        catch (OperationCanceledException)
        {
            isDone = true;
            Status = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            isDone = true;
            Status = "";
            Failure = error;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
