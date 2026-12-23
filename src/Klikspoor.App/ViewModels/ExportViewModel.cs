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

public sealed partial class ExportViewModel(Guide guide, int stepIndex, GuideStore store, ExportStyle style, SettingsViewModel settings) : ObservableObject
{
    private readonly CancellationTokenSource cancellation = new();

    [ObservableProperty]
    private ExportFormat format;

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

    private ExportStyle Style => style with { ShowsCredit = ShowsCredit };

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

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        var chosen = Format;
        var look = Style;
        if (ChoosePath(chosen, FileNames.FromTitle(guide.Title)) is not { } path)
        {
            return;
        }

        await RunAsync(async progress =>
        {
            ResultPath = await Task.Run(() =>
            {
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
            return chosen switch
            {
                ExportFormat.Pdf => "Je PDF is klaar.",
                ExportFormat.Word => "Je Word-document is klaar.",
                ExportFormat.Html => "Je HTML-bestand is klaar.",
                _ => "Je map met afbeeldingen is klaar.",
            };
        }, "Opslaan lukt niet. Staat het bestand nog open, of mag je niet in deze map opslaan?");
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CopyGuideAsync() => RunAsync(async progress =>
    {
        var look = Style;
        var (html, text) = await Task.Run(() =>
        {
            var document = ExportDocument.Create(guide, store, look, progress, cancellation.Token);
            return (HtmlExporter.CreateClipboardData(document), HtmlExporter.CreatePlainText(document));
        });
        return CopyHtml(html, text) ? "Je handleiding is gekopieerd. Plak met Ctrl + V." : null;
    }, ReadError);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CopyStepAsync() => RunAsync(async _ =>
    {
        var look = Style;
        var step = guide.Steps[Math.Max(0, stepIndex)];
        var image = await Task.Run(() =>
        {
            var original = StepRenderer.LoadImage(store.GetImagePath(guide.Id, step.ImageFileName));
            return StepRenderer.Render(original, step, look.Palette, original.PixelWidth);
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
