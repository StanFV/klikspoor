using System.IO;
using Klikspoor.Core.Storage;

namespace Klikspoor.Export;

public static class PngExporter
{
    /// <summary>Always makes a new folder, so existing files are never overwritten.</summary>
    /// <returns>The path of the new folder.</returns>
    public static string Save(ExportDocument document, string parentFolder)
    {
        var name = FileNames.FromTitle(document.Title);
        var folder = Path.Combine(parentFolder, name);
        for (var i = 2; Directory.Exists(folder) || File.Exists(folder); i++)
        {
            folder = Path.Combine(parentFolder, $"{name} ({i})");
        }

        var digits = Math.Max(2, document.Steps.Count.ToString().Length);
        foreach (var step in document.Steps)
        {
            var path = Path.Combine(folder, $"Stap {step.Number.ToString().PadLeft(digits, '0')}.png");
            SafeFile.Write(path, stream => stream.Write(step.Png));
        }

        return folder;
    }
}

public static class FileNames
{
    private const int MaximumLength = 80;
    private static readonly string[] Reserved =
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })];

    /// <summary>Turns a title into a name that Windows accepts.</summary>
    public static string FromTitle(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var name = new string(title.Select(c => invalid.Contains(c) ? '-' : c).ToArray());
        name = name[..Math.Min(name.Length, MaximumLength)].Trim(' ', '.', '-');
        return name.Length == 0 || Reserved.Contains(name.Split('.')[0], StringComparer.OrdinalIgnoreCase) ? "Handleiding" : name;
    }
}
