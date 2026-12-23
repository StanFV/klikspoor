using System.IO;
using System.Text.Json;
using Klikspoor.Core.Model;

namespace Klikspoor.Core.Storage;

public sealed class SettingsStore(string path)
{
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Klikspoor", "settings.json");

    /// <summary>Returns the default settings when the file is missing or damaged.</summary>
    public AppSettings Load()
    {
        try
        {
            return JsonFile.Read<AppSettings>(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings) => JsonFile.Write(path, settings);
}
