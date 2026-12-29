namespace Oushodh;

/// <summary>The short record of a manufacturer that lists give. <see cref="OushodhClient.GetManufacturerAsync"/> answers the rest.</summary>
public class ManufacturerCard : OushodhModel
{
    /// <summary>The manufacturer's ID. It stays the same from one data update to the next.</summary>
    public int Id { get; init; }

    /// <summary>The name as the DGDA register spells it.</summary>
    public string Name { get; init; } = "";

    /// <summary>The register that lists it, such as <c>allopathic</c> or <c>herbal</c>.</summary>
    public string? MedicineType { get; init; }

    /// <summary>How many medicines it makes, divisions included.</summary>
    public int Medicines { get; init; }

    /// <summary>When this record last changed.</summary>
    public DateTimeOffset UpdatedAt { get; init; }
}
