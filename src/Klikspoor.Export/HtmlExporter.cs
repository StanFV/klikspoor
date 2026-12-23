using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Media;
using Klikspoor.Core.Storage;

namespace Klikspoor.Export;

public static class HtmlExporter
{
    private const string Fonts = "'Atkinson Hyperlegible Next', 'Segoe UI', sans-serif";

    /// <summary>One file with the images and fonts inside. It loads nothing from the internet and contains no script.</summary>
    public static void Save(ExportDocument document, string path) =>
        SafeFile.Write(path, stream => stream.Write(Encoding.UTF8.GetBytes(CreatePage(document))));

    public static string CreatePage(ExportDocument document)
    {
        var style = document.Style;
        var night = Hex(style.Palette.Night);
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
            /* Atkinson Hyperlegible Next, SIL Open Font License 1.1 */
            @font-face { font-family: 'Atkinson Hyperlegible Next'; font-weight: 400; src: url(data:font/ttf;base64,{{Font("Regular")}}) format("truetype"); }
            @font-face { font-family: 'Atkinson Hyperlegible Next'; font-weight: 700; src: url(data:font/ttf;base64,{{Font("Bold")}}) format("truetype"); }
            body { margin: 0 auto; padding: 48px 24px; max-width: 860px; background: {{Hex(style.Palette.White)}}; color: {{night}}; font: 17px/1.5 {{Fonts}}; }
            h1 { margin: 0 0 16px; font-size: 40px; line-height: 1.15; overflow-wrap: anywhere; }
            p { margin: 0 0 8px; overflow-wrap: anywhere; }
            ol { margin: 44px 0 0; padding: 0; list-style: none; }
            li { position: relative; padding: 0 0 36px 58px; }
            li::before { content: ""; position: absolute; left: 14px; top: 17px; bottom: -17px; width: 6px; background: {{night}}; }
            li:last-child::before { display: none; }
            li > b { position: absolute; left: 0; top: 0; box-sizing: border-box; min-width: 34px; height: 34px; border: 5px solid {{night}}; border-radius: 17px; background: {{Hex(style.Palette.White)}}; font-size: 16px; line-height: 24px; text-align: center; }
            h2 { margin: 0 0 8px; font-size: 22px; line-height: 34px; overflow-wrap: anywhere; }
            img { display: block; box-sizing: border-box; width: 100%; height: auto; margin-top: 12px; border: 1px solid {{Hex(style.ImageBorder)}}; }
            footer { margin-top: 48px; color: {{Hex(style.Caption)}}; font-size: 15px; }
            @page { size: A4; margin: 16mm; @bottom-right { content: "Pagina " counter(page) " van " counter(pages); font: 10pt {{Fonts}}; color: {{Hex(style.Caption)}}; } }
            @media print { body { padding: 0; max-width: none; } li { break-inside: avoid; } img { max-height: 200mm; width: auto; max-width: 100%; } * { print-color-adjust: exact; -webkit-print-color-adjust: exact; } }
            </style>
            </head>
            <body>
            <h1>{{Encode(document.Title)}}</h1>

            """);
        AppendParagraphs(html, document.Introduction, "");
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

        return html.Append("</body>\n</html>\n").ToString();
    }

    /// <summary>Simpler HTML for pasting: Word and Outlook only understand styles on the elements themselves.</summary>
    public static string CreateFragment(ExportDocument document)
    {
        var palette = document.Style.Palette;
        var font = $"font-family:{Fonts};color:{Hex(palette.Night)}";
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
        string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}");

    private static string Font(string weight) => Convert.ToBase64String(ExportDocument.GetFont($"AtkinsonHyperlegibleNext-{weight}"));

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
