namespace Oushodh;

internal sealed class LookupResponse
{
    public IReadOnlyList<LookupResult> Items { get; init; } = [];
}

internal sealed class LookupRequest
{
    public IReadOnlyList<string> Refs { get; init; } = [];
}
