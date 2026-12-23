using System.IO;

namespace Klikspoor.Core.Storage;

/// <summary>
/// The place of everything this app stores. The name differs from other editions of Klikspoor,
/// so they can be on one computer without changing each other's guides.
/// </summary>
public static class AppFolders
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Klikspoor.Open");

    public static string Guides => Path.Combine(Root, "Guides");

    public static string SettingsFile => Path.Combine(Root, "settings.json");
}
