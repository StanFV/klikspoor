using System.IO;

namespace Klikspoor.Core.Storage;

/// <summary>
/// The place of everything this app stores. The name differs from other editions of Klikspoor,
/// so they can be on one computer without changing each other's guides.
/// </summary>
public sealed record AppFolders(string Root)
{
    public static AppFolders Standard { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Klikspoor.Open"));

    public string Guides => Path.Combine(Root, "Guides");

    public string Templates => Path.Combine(Root, "Templates");

    public string SettingsFile => Path.Combine(Root, "settings.json");
}
