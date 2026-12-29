using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Oushodh;

/// <summary>The Oushodh API client. Every method is a read, so every retry is safe.</summary>
public sealed class OushodhClient : IDisposable
{
    private readonly string _baseUrl;
    private readonly HttpTransport _transport;

    /// <summary>Makes a client. <paramref name="apiKey"/> defaults to the <c>OUSHODH_API_KEY</c> environment variable.</summary>
    /// <exception cref="OushodhException">There is no API key.</exception>
    public OushodhClient(string? apiKey = null, OushodhClientOptions? options = null)
    {
        options ??= new OushodhClientOptions();

        var key = string.IsNullOrEmpty(apiKey) ? Environment.GetEnvironmentVariable("OUSHODH_API_KEY") : apiKey;

        if (string.IsNullOrEmpty(key))
        {
            throw new OushodhException("No API key. Pass apiKey or set the OUSHODH_API_KEY environment variable.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxRetries);

        _baseUrl = options.BaseUrl.ToString().TrimEnd('/');
        _transport = new HttpTransport(key, _baseUrl, options);
    }

    internal Func<TimeSpan, CancellationToken, Task> Sleep
    {
        get => _transport.Sleep;
        set => _transport.Sleep = value;
    }

    /// <summary>The account the key belongs to. Use it to check that a key works.</summary>
    public async Task<Meta> GetMetaAsync(CancellationToken cancellationToken = default)
    {
        return await GetJsonAsync("/v1/meta", OushodhJsonContext.Default.Meta, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One page of medicines as short records, in the order of their permanent number.</summary>
    /// <param name="limit">Medicines on one page, 1 to 10. The API's default is 10; a bigger number returns 10.</param>
    /// <param name="cursor">The <see cref="Page{T}.Next"/> of the page before.</param>
    /// <param name="updatedSince">Only medicines changed at or after this time, oldest change first. Sent in UTC, to the second.</param>
    /// <param name="q">Only medicines whose brand, generic or manufacturer starts with these words, or whose ID matches.</param>
    /// <param name="generic">Only medicines with this generic name.</param>
    /// <param name="form">Only medicines in this dosage form, such as <c>Tablet</c>.</param>
    /// <param name="manufacturer">Only medicines of this manufacturer ID, divisions included.</param>
    /// <param name="type">Only medicines of this medicine system: <c>allopathic</c>, <c>homoeopathic</c>, <c>herbal</c>, <c>ayurvedic</c> or <c>unani</c>. Another value answers 400.</param>
    /// <param name="dgdaListed"><c>true</c>: only medicines on the DGDA register. <c>false</c>: only those not on it.</param>
    /// <param name="cancellationToken">Cancels the call. The parameters after it are optional: pass them by name.</param>
    /// <param name="expand"><c>manufacturer</c> gives each medicine's whole manufacturer in place of its ID and name. Needs a paid plan.</param>
    public async Task<Page<MedicineCard>> ListMedicinesAsync(
        int? limit = null,
        string? cursor = null,
        DateTimeOffset? updatedSince = null,
        string? q = null,
        string? generic = null,
        string? form = null,
        int? manufacturer = null,
        CancellationToken cancellationToken = default,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        var path = MedicinesPath(limit, cursor, updatedSince, q, generic, form, manufacturer, type, dgdaListed, expand);

        return await GetJsonAsync(path, OushodhJsonContext.Default.PageMedicineCard, cancellationToken).ConfigureAwait(false);
    }

    /// <summary><see cref="ListMedicinesAsync"/> with whole records. It needs a paid plan.</summary>
    public async Task<Page<Medicine>> ListMedicinesFullAsync(
        int? limit = null,
        string? cursor = null,
        DateTimeOffset? updatedSince = null,
        string? q = null,
        string? generic = null,
        string? form = null,
        int? manufacturer = null,
        CancellationToken cancellationToken = default,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        var path = MedicinesPath(limit, cursor, updatedSince, q, generic, form, manufacturer, type, dgdaListed, expand, "full");

        return await GetJsonAsync(path, OushodhJsonContext.Default.PageMedicine, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Every medicine as a short record, page after page to the end. It takes the same filters as <see cref="ListMedicinesAsync"/>.</summary>
    public IAsyncEnumerable<MedicineCard> ListAllMedicinesAsync(
        int? limit = null,
        DateTimeOffset? updatedSince = null,
        string? q = null,
        string? generic = null,
        string? form = null,
        int? manufacturer = null,
        CancellationToken cancellationToken = default,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        return AllAsync((cursor, token) => ListMedicinesAsync(limit, cursor, updatedSince, q, generic, form, manufacturer, token, type, dgdaListed, expand), cancellationToken);
    }

    /// <summary><see cref="ListAllMedicinesAsync"/> with whole records. It needs a paid plan.</summary>
    public IAsyncEnumerable<Medicine> ListAllMedicinesFullAsync(
        int? limit = null,
        DateTimeOffset? updatedSince = null,
        string? q = null,
        string? generic = null,
        string? form = null,
        int? manufacturer = null,
        CancellationToken cancellationToken = default,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        return AllAsync((cursor, token) => ListMedicinesFullAsync(limit, cursor, updatedSince, q, generic, form, manufacturer, token, type, dgdaListed, expand), cancellationToken);
    }

    /// <summary>The best matches for a person typing a name, as short records, best match first. There is no cursor.</summary>
    /// <param name="q">Brand, generic, manufacturer or alternate-name words, or an ID.</param>
    /// <param name="limit">Most medicines to return, 1 to 10. The API's default is 10; a bigger number returns 10.</param>
    /// <param name="cancellationToken">Cancels the call. The parameters after it are optional filters: pass them by name.</param>
    /// <param name="offset">How many of the best matches to skip, to show the next page. The API's default is 0.</param>
    /// <param name="form">Only medicines in this dosage form, such as <c>Tablet</c>.</param>
    /// <param name="manufacturer">Only medicines of this manufacturer ID.</param>
    /// <param name="type">Only medicines of this medicine system: <c>allopathic</c>, <c>homoeopathic</c>, <c>herbal</c>, <c>ayurvedic</c> or <c>unani</c>. Another value answers 400.</param>
    /// <param name="dgdaListed"><c>true</c>: only medicines on the DGDA register. <c>false</c>: only those not on it.</param>
    /// <param name="expand"><c>manufacturer</c> gives each medicine's whole manufacturer in place of its ID and name. Needs a paid plan.</param>
    public async Task<SearchResult<MedicineCard>> SearchAsync(
        string q,
        int? limit = null,
        CancellationToken cancellationToken = default,
        int? offset = null,
        string? form = null,
        int? manufacturer = null,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        var path = SearchPath(q, limit, offset, form, manufacturer, type, dgdaListed, expand);

        return await GetJsonAsync(path, OushodhJsonContext.Default.SearchResultMedicineCard, cancellationToken).ConfigureAwait(false);
    }

    /// <summary><see cref="SearchAsync"/> with whole records. It needs a paid plan.</summary>
    public async Task<SearchResult<Medicine>> SearchFullAsync(
        string q,
        int? limit = null,
        CancellationToken cancellationToken = default,
        int? offset = null,
        string? form = null,
        int? manufacturer = null,
        string? type = null,
        bool? dgdaListed = null,
        string? expand = null)
    {
        var path = SearchPath(q, limit, offset, form, manufacturer, type, dgdaListed, expand, "full");

        return await GetJsonAsync(path, OushodhJsonContext.Default.SearchResultMedicine, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Find exact GTIN matches. The API validates the check digit and returns reviewed package matches only, always as whole records.</summary>
    /// <param name="code">GTIN-8, GTIN-12, GTIN-13 or GTIN-14 digits.</param>
    /// <param name="limit">Medicines on one page, 1 to 10. The API's default is 10; a bigger number returns 10.</param>
    /// <param name="offset">Number of exact matches to skip. The API's default is 0.</param>
    /// <param name="expand">Set to <c>manufacturer</c> to include the manufacturer object. Needs a paid plan: a free key gets <c>403 plan_required</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<SearchResult<Medicine>> SearchByBarcodeAsync(
        string code,
        int? limit = null,
        int? offset = null,
        string? expand = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);

        var path = "/v1/medicines/barcode" + Query(
            ("code", code),
            ("limit", limit?.ToString(CultureInfo.InvariantCulture)),
            ("offset", offset?.ToString(CultureInfo.InvariantCulture)),
            ("expand", expand));

        return await GetJsonAsync(path, OushodhJsonContext.Default.SearchResultMedicine, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One medicine, with its monograph. The answer always carries the medicine's current ID.</summary>
    /// <param name="reference">The medicine's ID in any profile, an old ID, or its UUID.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <param name="expand"><c>manufacturer</c> gives the whole manufacturer in place of its ID and name. Needs a paid plan.</param>
    public async Task<MedicineDetail> GetMedicineAsync(string reference, CancellationToken cancellationToken = default, string? expand = null)
    {
        ArgumentNullException.ThrowIfNull(reference);

        var path = "/v1/medicines/" + Uri.EscapeDataString(reference) + Query(("expand", expand));

        return await GetJsonAsync(path, OushodhJsonContext.Default.MedicineDetail, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Up to 10 medicines in one call, one <see cref="LookupResult"/> per ref, in the order sent. A ref that finds
    /// nothing, or more than one medicine, carries an <see cref="LookupResult.Error"/> instead of a medicine.
    /// Each ref counts as one request against your plan.
    /// </summary>
    /// <param name="refs">1 to 10 medicine IDs in any profile, old IDs, or UUIDs. The API answers 400 for any other count.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <param name="expand"><c>manufacturer</c> gives each medicine's whole manufacturer in place of its ID and name. Needs a paid plan.</param>
    public async Task<IReadOnlyList<LookupResult>> LookupMedicinesAsync(IEnumerable<string> refs, CancellationToken cancellationToken = default, string? expand = null)
    {
        ArgumentNullException.ThrowIfNull(refs);

        var body = JsonSerializer.Serialize(new LookupRequest { Refs = [.. refs] }, OushodhJsonContext.Default.LookupRequest);
        var response = await GetJsonAsync("/v1/medicines/lookup" + Query(("expand", expand)), OushodhJsonContext.Default.LookupResponse, cancellationToken, body).ConfigureAwait(false);

        return response.Items;
    }

    /// <summary>One page of manufacturers with at least one medicine, as short records in ID order.</summary>
    /// <param name="limit">Manufacturers on one page, 1 to 10. The API's default is 10; a bigger number returns 10.</param>
    /// <param name="cursor">The <see cref="Page{T}.Next"/> of the page before.</param>
    /// <param name="updatedSince">Only manufacturers changed at or after this time, oldest change first. Sent in UTC, to the second.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<Page<ManufacturerCard>> ListManufacturersAsync(
        int? limit = null,
        string? cursor = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        return await GetJsonAsync(ManufacturersPath(limit, cursor, updatedSince), OushodhJsonContext.Default.PageManufacturerCard, cancellationToken).ConfigureAwait(false);
    }

    /// <summary><see cref="ListManufacturersAsync"/> with whole records.</summary>
    public async Task<Page<Manufacturer>> ListManufacturersFullAsync(
        int? limit = null,
        string? cursor = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        return await GetJsonAsync(ManufacturersPath(limit, cursor, updatedSince, "full"), OushodhJsonContext.Default.PageManufacturer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Every manufacturer as a short record, page after page to the end. It takes the same filters as <see cref="ListManufacturersAsync"/>.</summary>
    public IAsyncEnumerable<ManufacturerCard> ListAllManufacturersAsync(
        int? limit = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        return AllAsync((cursor, token) => ListManufacturersAsync(limit, cursor, updatedSince, token), cancellationToken);
    }

    /// <summary><see cref="ListAllManufacturersAsync"/> with whole records.</summary>
    public IAsyncEnumerable<Manufacturer> ListAllManufacturersFullAsync(
        int? limit = null,
        DateTimeOffset? updatedSince = null,
        CancellationToken cancellationToken = default)
    {
        return AllAsync((cursor, token) => ListManufacturersFullAsync(limit, cursor, updatedSince, token), cancellationToken);
    }

    /// <summary>One manufacturer.</summary>
    /// <param name="id">The manufacturer's ID, as <c>Medicine.Manufacturer.Id</c> gives it.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="NotFoundException">There is no such manufacturer.</exception>
    public async Task<Manufacturer> GetManufacturerAsync(int id, CancellationToken cancellationToken = default)
    {
        var path = "/v1/manufacturers/" + id.ToString(CultureInfo.InvariantCulture);

        return await GetJsonAsync(path, OushodhJsonContext.Default.Manufacturer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The address of a picture, as <see cref="MedicineCard.ProductImage"/> gives it. It needs no key.</summary>
    /// <param name="file">The picture's file name: its SHA-256 and <c>.jpg</c>, <c>.png</c> or <c>.webp</c>.</param>
    public string GetImageUrl(string file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return $"{_baseUrl}/v1/images/{Uri.EscapeDataString(file)}";
    }

    /// <summary>A picture's bytes (JPEG, PNG or WebP). The request carries no key.</summary>
    /// <param name="file">The picture's file name: its SHA-256 and <c>.jpg</c>, <c>.png</c> or <c>.webp</c>. Not a URL.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    public async Task<byte[]> GetImageAsync(string file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        return await _transport.SendAsync("/v1/images/" + Uri.EscapeDataString(file), false, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _transport.Dispose();
    }

    private async Task<T> GetJsonAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancellationToken, string? jsonBody = null)
    {
        var body = await _transport.SendAsync(path, true, cancellationToken, jsonBody).ConfigureAwait(false);

        return JsonSerializer.Deserialize(body, type) ?? throw new OushodhException("The API sent an empty answer");
    }

    private static async IAsyncEnumerable<T> AllAsync<T>(
        Func<string?, CancellationToken, Task<Page<T>>> list,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string? cursor = null;

        do
        {
            var page = await list(cursor, cancellationToken).ConfigureAwait(false);

            foreach (var item in page.Items)
            {
                yield return item;
            }

            cursor = page.Next;
        }
        while (cursor is not null);
    }

    private static string MedicinesPath(
        int? limit, string? cursor, DateTimeOffset? updatedSince, string? q, string? generic, string? form, int? manufacturer, string? type, bool? dgdaListed, string? expand, string? view = null)
    {
        return "/v1/medicines" + Query(
            ("limit", Number(limit)),
            ("cursor", cursor),
            ("updated_since", Utc(updatedSince)),
            ("q", q),
            ("generic", generic),
            ("form", form),
            ("manufacturer", Number(manufacturer)),
            ("type", type),
            ("dgda_listed", Flag(dgdaListed)),
            ("expand", expand),
            ("view", view));
    }

    private static string SearchPath(
        string q, int? limit, int? offset, string? form, int? manufacturer, string? type, bool? dgdaListed, string? expand, string? view = null)
    {
        ArgumentNullException.ThrowIfNull(q);

        return "/v1/medicines/search" + Query(
            ("q", q),
            ("limit", Number(limit)),
            ("offset", Number(offset)),
            ("form", form),
            ("manufacturer", Number(manufacturer)),
            ("type", type),
            ("dgda_listed", Flag(dgdaListed)),
            ("expand", expand),
            ("view", view));
    }

    private static string ManufacturersPath(int? limit, string? cursor, DateTimeOffset? updatedSince, string? view = null)
    {
        return "/v1/manufacturers" + Query(("limit", Number(limit)), ("cursor", cursor), ("updated_since", Utc(updatedSince)), ("view", view));
    }

    private static string? Number(int? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Utc(DateTimeOffset? value) => value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string? Flag(bool? value) => value is null ? null : value.Value ? "true" : "false";

    private static string Query(params (string Name, string? Value)[] parameters)
    {
        var query = new StringBuilder();

        foreach (var (name, value) in parameters)
        {
            if (value is null)
            {
                continue;
            }

            query.Append(query.Length == 0 ? '?' : '&').Append(name).Append('=').Append(Uri.EscapeDataString(value));
        }

        return query.ToString();
    }
}
