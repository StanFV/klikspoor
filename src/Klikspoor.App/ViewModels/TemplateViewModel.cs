using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Klikspoor.Core.Model;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;
using Klikspoor.Export;

namespace Klikspoor.App.ViewModels;

/// <summary>Makes or changes one export template. Nothing is stored before the user saves.</summary>
public sealed partial class TemplateViewModel : ObservableObject
{
    private const double ReadableContrast = 4.5;
    private const double VisibleContrast = 2;

    private readonly TemplateStore store;
    private readonly ExportStyle standard;
    private readonly ExportTemplate template;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(HasProblem))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(HasProblem), nameof(AccentBrush), nameof(OnAccentBrush))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string accent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problem), nameof(HasProblem), nameof(TextBrush), nameof(CaptionBrush), nameof(OnAccentBrush))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string text;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewFont))]
    private string font;

    [ObservableProperty]
    private IReadOnlyList<string> fonts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLogo))]
    private ImageSource? logo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string error = "";

    private byte[]? logoFile;

    /// <param name="template">Null for a new one, which starts with the colours of Klikspoor.</param>
    public TemplateViewModel(TemplateStore store, ExportStyle standard, ExportTemplate? template)
    {
        this.store = store;
        this.standard = standard;
        IsNew = template is null;
        this.template = template ?? new ExportTemplate
        {
            Accent = ColorTools.ToText(standard.Palette.Click),
            Text = ColorTools.ToText(standard.Palette.Night),
        };
        (name, accent, text) = (this.template.Name, this.template.Accent, this.template.Text);
        font = this.template.Font ?? ExportFont.StandardName;
        fonts = new[] { ExportFont.StandardName, font }.Distinct().ToList();
        try
        {
            SetLogo(IsNew ? null : store.LoadLogo(this.template.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            error = "Het logo van dit sjabloon kan niet worden gelezen. Kies het opnieuw.";
        }
    }

    public bool IsNew { get; }

    public bool IsExisting => !IsNew;

    public string Heading => IsNew ? "Nieuw sjabloon" : "Sjabloon aanpassen";

    public bool HasLogo => Logo is not null;

    public bool HasError => Error.Length > 0;

    public bool HasProblem => Problem.Length > 0;

    /// <summary>Why the template cannot be saved yet.</summary>
    public string Problem => Name.Trim().Length == 0 ? "Geef het sjabloon een naam."
        : ColorTools.Parse(Accent) is not { } click ? "De accentkleur klopt niet. Schrijf hem als #D3145A."
        : ColorTools.Parse(Text) is not { } night ? "De tekstkleur klopt niet. Schrijf hem als #2A1338."
        : ColorTools.GetContrast(night, standard.Palette.White) < ReadableContrast ? "De tekstkleur is te licht om te lezen op wit. Kies een donkerdere kleur."
        : ColorTools.GetContrast(click, standard.Palette.White) < VisibleContrast ? "De accentkleur valt weg op wit. Kies een donkerdere kleur."
        : "";

    public Color AccentColor => ColorTools.Parse(Accent) ?? standard.Palette.Click;

    public Color TextColor => ColorTools.Parse(Text) ?? standard.Palette.Night;

    public Brush AccentBrush => new SolidColorBrush(AccentColor);

    public Brush TextBrush => new SolidColorBrush(TextColor);

    public Brush OnAccentBrush => new SolidColorBrush(Style.Palette.OnClick);

    public Brush CaptionBrush => new SolidColorBrush(Style.Caption);

    public FontFamily PreviewFont => Font == ExportFont.StandardName ? standard.Palette.Font : new FontFamily(Font);

    /// <summary>Set after saving.</summary>
    public ExportTemplate? Saved { get; private set; }

    public event Action? Closed;

    private bool CanSave => !HasProblem;

    private ExportStyle Style => standard.Apply(template with { Accent = Accent, Text = Text }, null, null);

    /// <summary>Looks through all fonts of Windows, which takes a moment.</summary>
    public async Task LoadFontsAsync()
    {
        var installed = await Task.Run(ExportFont.ListInstalled);
        var chosen = Font;
        Fonts = installed.Append(chosen).Where(f => f != ExportFont.StandardName).Distinct()
            .Order(StringComparer.CurrentCultureIgnoreCase).Prepend(ExportFont.StandardName).ToList();
        Font = chosen;
    }

    public void ChooseLogo(string path)
    {
        try
        {
            SetLogo(LogoImage.ReadAsPng(path));
            Error = "";
        }
        catch (InvalidDataException)
        {
            Error = "Dit logo is wit en valt weg op een witte pagina. Kies een donkere versie.";
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or XmlException or ArgumentException or OverflowException)
        {
            Error = "Klikspoor kan dit bestand niet goed tekenen. Kies het logo als PNG.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "Dit bestand kan niet worden gelezen. Is het nog open in een ander programma?";
        }
    }

    [RelayCommand]
    private void RemoveLogo() => SetLogo(null);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        var changed = template with
        {
            Name = Name.Trim(),
            Accent = ColorTools.ToText(AccentColor),
            Text = ColorTools.ToText(TextColor),
            Font = Font == ExportFont.StandardName ? null : Font,
        };
        try
        {
            store.Save(changed, logoFile);
            Saved = changed;
            Closed?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "Het sjabloon kan niet worden opgeslagen. Is de schijf vol?";
        }
    }

    public void Delete()
    {
        try
        {
            store.MoveToRecycleBin(template.Id);
            Closed?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Error = "Het sjabloon kan niet naar de prullenbak.";
        }
    }

    private void SetLogo(byte[]? file)
    {
        ImageSource? image = null;
        if (file is not null)
        {
            using var stream = new MemoryStream(file);
            image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        logoFile = file;
        Logo = image;
    }
}
