namespace Oushodh;

/// <summary>A division or another spelling linked to a manufacturer.</summary>
public class ManufacturerName : OushodhModel
{
    public string Name { get; init; } = "";

    /// <summary><c>division</c>: a division or unit. <c>name</c>: another spelling.</summary>
    public string Role { get; init; } = "";
}
