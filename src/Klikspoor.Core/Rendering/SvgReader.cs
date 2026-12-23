using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;

namespace Klikspoor.Core.Rendering;

/// <summary>
/// Reads simple, filled SVG logos without an extra package. Anything it cannot draw
/// faithfully throws <see cref="NotSupportedException"/>, so a logo is never shown distorted.
/// </summary>
public static partial class SvgReader
{
    private static readonly string[] IgnoredElements = ["defs", "style", "title", "desc", "metadata"];
    private static readonly string[] UnsupportedAttributes =
        ["transform", "clip-path", "mask", "filter", "stroke", "opacity", "fill-opacity"];

    public static DrawingImage Load(Stream stream)
    {
        // No resolver: a logo file must never cause network traffic.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(stream, settings);
        var root = XDocument.Load(reader).Root!;
        if (root.Name.LocalName != "svg")
        {
            throw new FormatException("Geen SVG-bestand.");
        }

        var classes = ReadClasses(root);
        var group = new DrawingGroup();
        // An invisible rectangle keeps the margins and the ratio of the original file.
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(ReadViewBox(root))));
        AddChildren(root, ResolveStyle(root, classes, new Style("black", FillRule.Nonzero)), classes, group);
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void AddChildren(XElement parent, Style inherited, Dictionary<string, Dictionary<string, string>> classes, DrawingGroup target)
    {
        foreach (var element in parent.Elements())
        {
            var name = element.Name.LocalName;
            if (IgnoredElements.Contains(name) || element.Name.Namespace != parent.Name.Namespace)
            {
                continue;
            }

            var style = ResolveStyle(element, classes, inherited);
            if (name == "g")
            {
                AddChildren(element, style, classes, target);
                continue;
            }

            var geometry = ReadGeometry(element, name, style.FillRule);
            if (style.Fill != "none")
            {
                target.Children.Add(new GeometryDrawing(ParseBrush(style.Fill), null, geometry));
            }
        }
    }

    private static Geometry ReadGeometry(XElement element, string name, FillRule fillRule)
    {
        var prefix = fillRule == FillRule.Nonzero ? "F1 " : "F0 ";
        return name switch
        {
            "path" => Geometry.Parse(prefix + Required(element, "d")),
            "polygon" => Geometry.Parse(prefix + "M" + Required(element, "points").Trim() + "Z"),
            "rect" when element.Attribute("rx") is null && element.Attribute("ry") is null =>
                new RectangleGeometry(new Rect(Number(element, "x"), Number(element, "y"), Number(element, "width"), Number(element, "height"))),
            "circle" => new EllipseGeometry(new Point(Number(element, "cx"), Number(element, "cy")), Number(element, "r"), Number(element, "r")),
            _ => throw new NotSupportedException($"SVG-element '{name}' wordt niet ondersteund."),
        };
    }

    private static Style ResolveStyle(XElement element, Dictionary<string, Dictionary<string, string>> classes, Style inherited)
    {
        // Lowest to highest priority: attributes, classes, inline style.
        var values = element.Attributes().Where(a => a.Name.Namespace == XNamespace.None)
            .ToDictionary(a => a.Name.LocalName, a => a.Value.Trim());
        foreach (var name in (element.Attribute("class")?.Value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (classes.TryGetValue(name, out var declarations))
            {
                Merge(values, declarations);
            }
        }

        Merge(values, ParseDeclarations(element.Attribute("style")?.Value ?? ""));

        foreach (var name in UnsupportedAttributes)
        {
            if (values.TryGetValue(name, out var value) && value is not ("none" or "1"))
            {
                throw new NotSupportedException($"SVG-eigenschap '{name}' wordt niet ondersteund.");
            }
        }

        return new Style(
            values.GetValueOrDefault("fill", inherited.Fill),
            values.TryGetValue("fill-rule", out var rule)
                ? rule == "evenodd" ? FillRule.EvenOdd : FillRule.Nonzero
                : inherited.FillRule);
    }

    private static Dictionary<string, Dictionary<string, string>> ReadClasses(XElement root)
    {
        var classes = new Dictionary<string, Dictionary<string, string>>();
        foreach (var style in root.Descendants().Where(e => e.Name.LocalName == "style"))
        {
            foreach (Match rule in CssRule().Matches(style.Value))
            {
                foreach (var selector in rule.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries))
                {
                    if (!SimpleClass().IsMatch(selector))
                    {
                        throw new NotSupportedException($"CSS-selector '{selector}' wordt niet ondersteund.");
                    }

                    if (!classes.TryGetValue(selector[1..], out var declarations))
                    {
                        classes[selector[1..]] = declarations = [];
                    }

                    Merge(declarations, ParseDeclarations(rule.Groups[2].Value));
                }
            }
        }

        return classes;
    }

    private static Dictionary<string, string> ParseDeclarations(string css)
    {
        var result = new Dictionary<string, string>();
        foreach (var declaration in css.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = declaration.Split(':', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
            {
                result[parts[0]] = parts[1];
            }
        }

        return result;
    }

    private static void Merge(Dictionary<string, string> target, Dictionary<string, string> source)
    {
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }
    }

    private static Rect ReadViewBox(XElement root)
    {
        if (root.Attribute("viewBox") is not { } viewBox)
        {
            return new Rect(0, 0, Number(root, "width"), Number(root, "height"));
        }

        var values = viewBox.Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
            .Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return values.Length == 4
            ? new Rect(values[0], values[1], values[2], values[3])
            : throw new FormatException("Ongeldige viewBox.");
    }

    private static Brush ParseBrush(string value)
    {
        try
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        }
        catch (FormatException)
        {
            throw new NotSupportedException($"SVG-kleur '{value}' wordt niet ondersteund.");
        }
    }

    private static string Required(XElement element, string name) =>
        element.Attribute(name)?.Value ?? throw new FormatException($"SVG-kenmerk '{name}' ontbreekt.");

    private static double Number(XElement element, string name)
    {
        var value = element.Attribute(name)?.Value ?? "0";
        return double.Parse(value.EndsWith("px") ? value[..^2] : value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"([^{}]+)\{([^}]*)\}")]
    private static partial Regex CssRule();

    [GeneratedRegex(@"^\.[\w-]+$")]
    private static partial Regex SimpleClass();

    private sealed record Style(string Fill, FillRule FillRule);
}
