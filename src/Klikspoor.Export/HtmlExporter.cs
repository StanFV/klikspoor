using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Media;
using Klikspoor.Core.Rendering;
using Klikspoor.Core.Storage;

namespace Klikspoor.Export;

public static class HtmlExporter
{

    /// <summary>One file with the images and fonts inside. It loads nothing from the internet and contains no script.</summary>
    public static void Save(ExportDocument document, string path) =>
        SafeFile.Write(path, stream => stream.Write(Encoding.UTF8.GetBytes(CreatePage(document))));

    public static string CreatePage(ExportDocument document)
    {
        var style = document.Style;
        var night = Hex(style.Palette.Night);
        var white = Hex(style.Palette.White);
        var fonts = Fonts(style.Font);
        var html = new StringBuilder();
        html.Append($$"""
            <!DOCTYPE html>
            <html lang="nl">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; font-src data:; style-src 'unsafe-inline'">
            <title>{{Encode(document.Title)}}</title>
            <style>
            {{FontFaces(style.Font)}}
            body { margin: 0; background: {{white}}; color: {{night}}; font: 17px/1.5 {{fonts}}; }
            main, .logo, .title, .about { box-sizing: border-box; margin: 0 auto; padding: 0 24px; max-width: 908px; }
            main { padding: 48px 24px; }
            .logo { padding: 32px 24px; }
            main .logo { margin: 0; padding: 0 0 24px; }
            .logo img { width: auto; height: auto; max-width: 300px; max-height: 72px; margin: 0; border: 0; }
            .title { display: flex; min-height: 300px; align-items: flex-end; padding: 48px 24px; }
            .title h1 { margin: 0; font-size: 48px; }
            .block { background: {{night}}; color: {{white}}; }
            .about { padding: 40px 24px 0; font-size: 18px; }
            .about .date { color: {{Hex(style.Caption)}}; }
            .cover + main { padding-top: 8px; }
            h1 { margin: 0 0 16px; font-size: 40px; line-height: 1.15; overflow-wrap: anywhere; }
            p { margin: 0 0 8px; overflow-wrap: anywhere; }
            ol { margin: 44px 0 0; padding: 0; list-style: none; }
            li { position: relative; padding: 0 0 36px 58px; }
            li::before { content: ""; position: absolute; left: 14px; top: 17px; bottom: -17px; width: 6px; background: {{night}}; }
            li:last-child::before { display: none; }
            li > b { position: absolute; left: 0; top: 0; box-sizing: border-box; min-width: 34px; height: 34px; border: 5px solid {{night}}; border-radius: 17px; background: {{white}}; font-size: 16px; line-height: 24px; text-align: center; }
            h2 { margin: 0 0 8px; font-size: 22px; line-height: 34px; overflow-wrap: anywhere; }
            img { display: block; box-sizing: border-box; width: 100%; height: auto; margin-top: 12px; border: 1px solid {{Hex(style.ImageBorder)}}; }
            footer { margin-top: 48px; color: {{Hex(style.Caption)}}; font-size: 15px; }
            @page { size: A4; margin: 16mm; @bottom-right { content: "Pagina " counter(page) " van " counter(pages); font: 10pt {{fonts}}; color: {{Hex(style.Caption)}}; } }
            {{(style.ShowsCover ? PrintedCover : "")}}
            @media print { main, .cover + main { padding: 0; max-width: none; } li { break-inside: avoid; } img { max-height: 200mm; width: auto; max-width: 100%; } * { print-color-adjust: exact; -webkit-print-color-adjust: exact; } }
            </style>
            </head>
            <body>

            """);
        if (style.ShowsCover)
        {
            var cover = new Cover(document);
            html.Append("<section class=\"cover\">\n");
            AppendLogo(html, style.Logo);
            html.Append($"<div class=\"block\"><div class=\"title\"><h1>{Encode(document.Title)}</h1></div></div>\n<div class=\"about\">\n");
            AppendParagraphs(html, document.Introduction, "");
            html.Append($"<p><strong>{cover.StepsText}</strong></p>\n<p class=\"date\">{cover.DateText}</p>\n</div>\n</section>\n<main>\n");
        }
        else
        {
            html.Append("<main>\n");
            AppendLogo(html, style.Logo);
            html.Append($"<h1>{Encode(document.Title)}</h1>\n");
            AppendParagraphs(html, document.Introduction, "");
        }

        html.Append("<ol>\n");
        foreach (var step in document.Steps)
        {
            html.Append($"<li><b aria-hidden=\"true\">{step.Number}</b>\n<h2>{Encode(step.Title)}</h2>\n");
            AppendParagraphs(html, step.Description, "");
            html.Append($"<img src=\"{DataUri(step)}\" width=\"{step.Width}\" height=\"{step.Height}\" alt=\"{Encode(step.ImageText)}\"></li>\n");
        }

        html.Append("</ol>\n");
        if (style.ShowsCredit)
        {
            html.Append($"<footer>{ExportStyle.Credit}</footer>\n");
        }

        return html.Append("</main>\n</body>\n</html>\n").ToString();
    }

    /// <summary>Simpler HTML for pasting: Word and Outlook only understand styles on the elements themselves.</summary>
    public static string CreateFragment(ExportDocument document)
    {
        var palette = document.Style.Palette;
        var font = $"font-family:{Fonts(document.Style.Font)};color:{Hex(palette.Night)}";
        var html = new StringBuilder($"<h1 style=\"{font};font-size:22pt\">{Encode(document.Title)}</h1>");
        AppendParagraphs(html, document.Introduction, $" style=\"{font};font-size:12pt\"");
        foreach (var step in document.Steps)
        {
            // At most 600 wide, just within the text width of a normal A4 page.
            var width = Math.Min(step.Width, 600);
            var height = (int)Math.Round((double)step.Height * width / step.Width);
            html.Append($"<h2 style=\"{font};font-size:16pt\">{step.Number}. {Encode(step.Title)}</h2>");
            AppendParagraphs(html, step.Description, $" style=\"{font};font-size:12pt\"");
            html.Append($"<p><img src=\"{DataUri(step)}\" width=\"{width}\" height=\"{height}\" alt=\"{Encode(step.ImageText)}\"></p>");
        }

        return html.ToString();
    }

    /// <summary>The Windows clipboard format for HTML: a header with byte positions, followed by the page.</summary>
    public static byte[] CreateClipboardData(ExportDocument document)
    {
        const string header = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string before = "<html><body><!--StartFragment-->";
        const string after = "<!--EndFragment--></body></html>";
        var fragment = CreateFragment(document);
        var startHtml = string.Format(CultureInfo.InvariantCulture, header, 0, 0, 0, 0).Length;
        var start = startHtml + before.Length;
        var end = start + Encoding.UTF8.GetByteCount(fragment);
        return Encoding.UTF8.GetBytes(
            string.Format(CultureInfo.InvariantCulture, header, startHtml, end + after.Length, start, end) + before + fragment + after);
    }

    public static string CreatePlainText(ExportDocument document)
    {
        var text = new StringBuilder(document.Title).AppendLine();
        foreach (var line in ExportDocument.SplitLines(document.Introduction))
        {
            text.AppendLine(line);
        }

        foreach (var step in document.Steps)
        {
            text.AppendLine().AppendLine($"{step.Number}. {step.Title}");
            foreach (var line in ExportDocument.SplitLines(step.Description))
            {
                text.AppendLine(line);
            }
        }

        return text.ToString();
    }

    internal static string Hex(Color color) =>
        ColorTools.ToText(color);

    /// <summary>On paper the cover fills the first page to its edges and has no page number.</summary>
    private const string PrintedCover = """
        @page :first { margin: 0; @bottom-right { content: none; } }
            @media print { .cover { break-after: page; } .logo { padding: 16mm; } .title { min-height: 118mm; padding: 13mm 16mm; } .about { padding: 13mm 16mm; } }
        """;

    private static string Fonts(ExportFont font) => $"'{Encode(font.Name.Replace("'", "").Replace("\\", ""))}', 'Segoe UI', sans-serif";

    /// <summary>The licence of other fonts often forbids a copy inside a web page. The reader then needs the font too, or sees Segoe UI.</summary>
    private static string FontFaces(ExportFont font)
    {
        if (!font.IsSupplied)
        {
            return "";
        }

        string Face(int weight, byte[] file) =>
            $"@font-face {{ font-family: '{font.Name}'; font-weight: {weight}; src: url(data:font/ttf;base64,{Convert.ToBase64String(file)}) format(\"truetype\"); }}";
        return $"/* {font.Name}, SIL Open Font License 1.1 */\n{Face(400, font.Regular)}\n{Face(700, font.Bold)}";
    }

    private static void AppendLogo(StringBuilder html, ExportLogo? logo)
    {
        if (logo is not null)
        {
            var (width, height) = logo.Fit(Cover.LogoWidth, Cover.LogoHeight);
            html.Append($"<div class=\"logo\"><img src=\"data:image/png;base64,{Convert.ToBase64String(logo.Png)}\" width=\"{width:0}\" height=\"{height:0}\" alt=\"Logo\"></div>\n");
        }
    }

    private static void AppendParagraphs(StringBuilder html, string text, string attributes)
    {
        foreach (var line in ExportDocument.SplitLines(text))
        {
            html.Append($"<p{attributes}>{Encode(line)}</p>\n");
        }
    }

    private static string DataUri(ExportStep step) => "data:image/png;base64," + Convert.ToBase64String(step.Png);

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
