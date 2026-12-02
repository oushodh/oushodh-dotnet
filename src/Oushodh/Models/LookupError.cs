namespace Oushodh;

/// <summary>Why a ref found no medicine.</summary>
public class LookupError : OushodhModel
{
    /// <summary><c>not_found</c> or <c>ambiguous</c>.</summary>
    public string Code { get; init; } = "";

    public string Message { get; init; } = "";
}
