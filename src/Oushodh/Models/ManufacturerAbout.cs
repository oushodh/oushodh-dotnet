namespace Oushodh;

/// <summary>A manufacturer's short profile in plain words.</summary>
public class ManufacturerAbout : OushodhModel
{
    public IReadOnlyList<string> Paragraphs { get; init; } = [];

    /// <summary><c>false</c> while no person has checked the text. A model writes it from the manufacturer's public pages.</summary>
    public bool Reviewed { get; init; }
}
