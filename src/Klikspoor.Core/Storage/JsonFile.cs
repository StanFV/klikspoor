using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Klikspoor.Core.Storage;

internal static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static T Read<T>(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, Options) ?? throw new InvalidDataException("Het bestand is leeg.");
    }

    public static string ToText<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T FromText<T>(string text) => JsonSerializer.Deserialize<T>(text, Options)!;

    public static void Write<T>(string path, T value) =>
        SafeFile.Write(path, stream => JsonSerializer.Serialize(stream, value, Options));
}

public static class SafeFile
{
    /// <summary>Writes to a temporary file first, so a crash never leaves a half-written original.</summary>
    public static void Write(string path, Action<Stream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        try
        {
            using (var stream = File.Create(temporary))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
