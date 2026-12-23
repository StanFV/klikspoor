using System.IO;

namespace Klikspoor.Tests;

internal sealed class TemporaryFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("klikspoor-test-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
