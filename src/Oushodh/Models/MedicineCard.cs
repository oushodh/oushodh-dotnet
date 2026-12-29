namespace Oushodh;

/// <summary>
/// The short record of a medicine that lists and name search give. A value no source gives is <c>null</c>.
/// <see cref="OushodhClient.GetMedicineAsync"/> answers the rest. A whole <see cref="Medicine"/> is a card too.
/// </summary>
public class MedicineCard : OushodhModel
{
    /// <summary>The medicine's ID in your account's ID profile. It never changes and is never reused.</summary>
    public string Id { get; init; } = "";

    /// <summary>The key that never changes. Store it to match a medicine across syncs.</summary>
    public string Uuid { get; init; } = "";

    /// <summary>Brand, strength and dosage form together.</summary>
    public string ProductName { get; init; } = "";

    public string Brand { get; init; } = "";

    public string? Strength { get; init; }

    public string? DosageForm { get; init; }

    public string? GenericName { get; init; }

    /// <summary>The company that makes it, or <c>null</c> when no source names one. Only <c>Id</c> and <c>Name</c> are filled without <c>expand</c>; <see cref="OushodhClient.GetManufacturerAsync"/> answers the rest.</summary>
    public Manufacturer? Manufacturer { get; init; }

    /// <summary>MRP in BDT of what <see cref="PricePer"/> names. <c>null</c> when the medicine has a price for each size: a whole <see cref="Medicine"/> has them in <see cref="Medicine.Prices"/>.</summary>
    public decimal? Price { get; init; }

    /// <summary>What <see cref="Price"/> buys, such as <c>unit</c>. Never show the price without it.</summary>
    public string? PricePer { get; init; }

    /// <summary>The address of the medicine's picture, or <c>null</c> when there is none.</summary>
    public string? ProductImage { get; init; }

    /// <summary>When any field of this record last changed. Sync uses it.</summary>
    public DateTimeOffset LastUpdated { get; init; }
}
