namespace Oushodh;

/// <summary>The answer for one ref of a batch lookup.</summary>
public class LookupResult : OushodhModel
{
    /// <summary>The ref as you sent it.</summary>
    public string Ref { get; init; } = "";

    /// <summary>The medicine, or <c>null</c> when <see cref="Error"/> says why there is none.</summary>
    public Medicine? Medicine { get; init; }

    /// <summary>Set when the ref found no single medicine.</summary>
    public LookupError? Error { get; init; }
}
