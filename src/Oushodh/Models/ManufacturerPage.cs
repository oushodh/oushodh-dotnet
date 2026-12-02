namespace Oushodh;

/// <summary>One page of manufacturers.</summary>
public class ManufacturerPage : OushodhModel
{
    public IReadOnlyList<Manufacturer> Items { get; init; } = [];

    /// <summary>Pass it back as <c>cursor</c> for the next page. <c>null</c> on the last page.</summary>
    public string? Next { get; init; }

    /// <summary>How many manufacturers match, across all pages.</summary>
    public int Total { get; init; }
}
