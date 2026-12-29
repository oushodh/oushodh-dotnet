using System.Text.Json.Serialization;

namespace Oushodh;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Meta))]
[JsonSerializable(typeof(Page<MedicineCard>))]
[JsonSerializable(typeof(Page<Medicine>))]
[JsonSerializable(typeof(SearchResult<MedicineCard>))]
[JsonSerializable(typeof(SearchResult<Medicine>))]
[JsonSerializable(typeof(MedicineDetail))]
[JsonSerializable(typeof(Page<ManufacturerCard>))]
[JsonSerializable(typeof(Page<Manufacturer>))]
[JsonSerializable(typeof(Manufacturer))]
[JsonSerializable(typeof(LookupResponse))]
[JsonSerializable(typeof(LookupRequest))]
internal sealed partial class OushodhJsonContext : JsonSerializerContext;
