using System.IO;
using System.Runtime.CompilerServices;

namespace Klikspoor.Tests;

internal static class Repository
{
    /// <summary>Based on this source file, so it also works when the build output is somewhere else.</summary>
    public static string Root { get; } = Path.GetFullPath(Path.Combine(GetFolder(), "..", ".."));

    private static string GetFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
