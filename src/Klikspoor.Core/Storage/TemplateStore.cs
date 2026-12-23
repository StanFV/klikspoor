using System.IO;
using System.Text.Json;
using Klikspoor.Core.Model;
using Microsoft.VisualBasic.FileIO;

namespace Klikspoor.Core.Storage;

/// <summary>Stores each export template as a folder with template.json and sometimes logo.png.</summary>
public sealed class TemplateStore(string rootFolder)
{
    /// <summary>In order of name. Skips templates that cannot be read.</summary>
    public IReadOnlyList<ExportTemplate> List()
    {
        var templates = new List<ExportTemplate>();
        if (!Directory.Exists(rootFolder))
        {
            return templates;
        }

        foreach (var folder in Directory.EnumerateDirectories(rootFolder))
        {
            try
            {
                if (Guid.TryParse(Path.GetFileName(folder), out var id))
                {
                    templates.Add(JsonFile.Read<ExportTemplate>(GetTemplatePath(id)) with { Id = id });
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                // A damaged template must not block the others.
            }
        }

        return templates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The PNG file, or null without a logo.</summary>
    public byte[]? LoadLogo(Guid id) => File.Exists(GetLogoPath(id)) ? File.ReadAllBytes(GetLogoPath(id)) : null;

    public void Save(ExportTemplate template, byte[]? logo)
    {
        if (logo is null)
        {
            if (Directory.Exists(GetFolder(template.Id)))
            {
                File.Delete(GetLogoPath(template.Id));
            }
        }
        else
        {
            SafeFile.Write(GetLogoPath(template.Id), stream => stream.Write(logo));
        }

        JsonFile.Write(GetTemplatePath(template.Id), template);
    }

    public void MoveToRecycleBin(Guid id) => FileSystem.DeleteDirectory(
        GetFolder(id), UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);

    private string GetFolder(Guid id) => Path.Combine(rootFolder, id.ToString());

    private string GetTemplatePath(Guid id) => Path.Combine(GetFolder(id), "template.json");

    private string GetLogoPath(Guid id) => Path.Combine(GetFolder(id), "logo.png");
}
