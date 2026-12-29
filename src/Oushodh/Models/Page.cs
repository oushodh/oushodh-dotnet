namespace Oushodh;

/// <summary>One page of a list.</summary>
/// <typeparam name="T">The record: a card, or the whole record from a <c>Full</c> method.</typeparam>
public class Page<T> : OushodhModel
{
    public IReadOnlyList<T> Items { get; init; } = [];

    /// <summary>Pass it back as <c>cursor</c> for the next page. <c>null</c> on the last page.</summary>
    public string? Next { get; init; }

    /// <summary>How many records match, across all pages.</summary>
    public int Total { get; init; }
}
