namespace Oushodh;

/// <summary>The best matches, best first, and the count of every match.</summary>
/// <typeparam name="T">The record: a card, or the whole medicine.</typeparam>
public class SearchResult<T> : OushodhModel
{
    public IReadOnlyList<T> Items { get; init; } = [];

    /// <summary>How many medicines match, including those past <c>limit</c>.</summary>
    public int Total { get; init; }
}
