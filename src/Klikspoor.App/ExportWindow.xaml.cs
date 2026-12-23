using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Klikspoor.App.ViewModels;
using Microsoft.Win32;

namespace Klikspoor.App;

public partial class ExportWindow : Window
{
    private readonly ExportViewModel viewModel;

    public ExportWindow(ExportViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        viewModel.ChoosePath = ChoosePath;
        viewModel.CopyHtml = (html, text) =>
        {
            var data = new DataObject();
            data.SetData(DataFormats.Html, new MemoryStream(html));
            data.SetData(DataFormats.UnicodeText, text);
            return TryCopy(() => Clipboard.SetDataObject(data, copy: true));
        };
        viewModel.CopyImage = image => TryCopy(() => Clipboard.SetImage(image));
        DataContext = viewModel;
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel.Cancel();
        base.OnClosed(e);
    }

    private string? ChoosePath(ExportFormat format, string name)
    {
        if (format == ExportFormat.Images)
        {
            var folder = new OpenFolderDialog { Title = "Kies waar de map met afbeeldingen komt" };
            return folder.ShowDialog(this) == true ? folder.FolderName : null;
        }

        var (extension, filter) = format switch
        {
            ExportFormat.Pdf => (".pdf", "PDF-bestand|*.pdf"),
            ExportFormat.Word => (".docx", "Word-document|*.docx"),
            _ => (".html", "HTML-bestand|*.html"),
        };
        var file = new SaveFileDialog
        {
            Title = "Exporteren",
            FileName = name + extension,
            DefaultExt = extension,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true,
        };
        return file.ShowDialog(this) == true ? file.FileName : null;
    }

    private static bool TryCopy(Action copy)
    {
        try
        {
            copy();
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    private void OnNewTemplate(object sender, RoutedEventArgs e) => EditTemplate(isNew: true);

    private void OnEditTemplate(object sender, RoutedEventArgs e) => EditTemplate(isNew: false);

    private void EditTemplate(bool isNew)
    {
        var before = viewModel.Choice?.Template;
        var editor = viewModel.CreateTemplateEditor(isNew);
        new TemplateWindow(editor) { Owner = this }.ShowDialog();
        // After deleting, the template is gone from the list and the style of Klikspoor is chosen.
        viewModel.ReloadTemplates(editor.Saved ?? before);
    }

    private void OnOpenResult(object sender, RoutedEventArgs e) =>
        Start(new ProcessStartInfo(viewModel.ResultPath!) { UseShellExecute = true });

    private void OnShowResult(object sender, RoutedEventArgs e) =>
        Start(new ProcessStartInfo("explorer.exe", $"/select,\"{viewModel.ResultPath}\""));

    private void Start(ProcessStartInfo info)
    {
        try
        {
            Process.Start(info)?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
        {
            viewModel.Failure = "Windows kan dit niet openen. Het bestand staat wel op de gekozen plek.";
        }
    }
}
