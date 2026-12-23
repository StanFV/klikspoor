namespace Klikspoor.Core.Model;

/// <summary>A style of the user's own for exports. The app itself never changes with it.</summary>
/// <remarks>The logo is a file beside the template.</remarks>
public sealed record ExportTemplate
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = "";

    /// <summary>Colours are written as #RRGGBB.</summary>
    public string Accent { get; init; } = "";

    /// <summary>For the text, the line with the stops and the cover.</summary>
    public string Text { get; init; } = "";

    /// <summary>Null means the font that comes with Klikspoor.</summary>
    public string? Font { get; init; }
}
