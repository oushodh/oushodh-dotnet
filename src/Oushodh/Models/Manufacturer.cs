namespace Oushodh;

/// <summary>
/// One manufacturer. A value no source gives is <c>null</c>. On a medicine the API sends only the ID and the name, unless
/// the request asks for <c>expand</c>: every other property is then <c>null</c>.
/// </summary>
public class Manufacturer : OushodhModel
{
    /// <summary>The manufacturer's ID. It stays the same from one data update to the next.</summary>
    public int Id { get; init; }

    /// <summary>The name as the DGDA register spells it.</summary>
    public string Name { get; init; } = "";

    /// <summary>Divisions and other spellings linked to this company.</summary>
    public IReadOnlyList<ManufacturerName>? Names { get; init; }

    /// <summary><c>true</c> when the DGDA company list names it.</summary>
    public bool? DgdaListed { get; init; }

    public string? Address { get; init; }

    /// <summary>The licence number, from the DGDA list.</summary>
    public string? Licence { get; init; }

    /// <summary>The licence number for biological products.</summary>
    public string? LicenceBio { get; init; }

    /// <summary>The licence number for other products.</summary>
    public string? LicenceNonBio { get; init; }

    /// <summary>Until when the licence is valid, as the DGDA list writes it.</summary>
    public string? LicenceValidUntil { get; init; }

    public string? DgdaStatus { get; init; }

    /// <summary>The register that lists it, such as <c>allopathic</c> or <c>herbal</c>.</summary>
    public string? MedicineType { get; init; }

    /// <summary>The manufacturer's own website.</summary>
    public string? Website { get; init; }

    /// <summary>A short profile, or <c>null</c> when there is none yet.</summary>
    public ManufacturerAbout? About { get; init; }

    /// <summary>How many medicines it makes, divisions included.</summary>
    public int? Medicines { get; init; }

    /// <summary>When this record last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}
