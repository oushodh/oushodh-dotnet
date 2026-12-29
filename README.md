# Oushodh for .NET

The official .NET SDK for the [Oushodh](https://oushodh.dev) medicine data API. Oushodh gives you medicine data for
Bangladesh, checked against the DGDA register: brands, generics, strengths, dosage forms, manufacturers, MRP prices,
pictures and the medical text of each medicine.

- .NET 10 (LTS) or .NET 11. Written in C#.
- No dependencies beyond .NET itself: `HttpClient` and `System.Text.Json`, with source-generated JSON, so it is safe
  for trimming and Native AOT.
- Every call is async and takes a `CancellationToken`.
- Nullable reference types throughout.
- Typed models that keep any field the API adds later.
- Retries with backoff, and `Retry-After` honoured on rate limits.

The full API reference is at [oushodh.dev/docs](https://oushodh.dev/docs).

## Install

Install it from NuGet:

```sh
dotnet add package Oushodh
```

## Get an API key

Sign up at [app.oushodh.dev/sign-up](https://app.oushodh.dev/sign-up) with your email or Google. A new account starts
free: one key on a test app, 300 requests a month and 10 a minute. On the API keys page, add a test app, then make a
key for it. A key starts with `oush_` and is shown once. Keep it on your server: a key inside an app can
be copied out of it. A production app needs a plan; plans start at $5 a month ([pricing](https://oushodh.dev/pricing)).

## Quick start

```csharp
using Oushodh;

using var client = new OushodhClient("YOUR_API_KEY"); // or set OUSHODH_API_KEY and call new OushodhClient()

var meta = await client.GetMetaAsync(); // check that the key works
Console.WriteLine($"{meta.Client} reads {meta.Medicines} medicines");

var result = await client.SearchAsync("napa 500", limit: 5);

foreach (var medicine in result.Items)
{
    Console.WriteLine($"{medicine.Id} {medicine.ProductName} {medicine.Price} {medicine.PricePer}");
}
```

With no key passed and no `OUSHODH_API_KEY`, the constructor throws an `OushodhException`. Dispose the client when you
are done.

## Methods

| Method                                                                                                      | Route                              | Returns                              |
| ----------------------------------------------------------------------------------------------------------- | ---------------------------------- | ------------------------------------ |
| `GetMetaAsync()`                                                                                            | `GET /v1/meta`                     | `Meta`                               |
| `ListMedicinesAsync(limit, cursor, updatedSince, q, generic, form, manufacturer, type, dgdaListed, expand)` | `GET /v1/medicines`                | `Page<MedicineCard>`                 |
| `ListAllMedicinesAsync(limit, updatedSince, q, generic, form, manufacturer, type, dgdaListed, expand)`      | `GET /v1/medicines`, each page     | `IAsyncEnumerable<MedicineCard>`     |
| `SearchAsync(q, limit, offset, form, manufacturer, type, dgdaListed, expand)`                               | `GET /v1/medicines/search`         | `SearchResult<MedicineCard>`         |
| `SearchByBarcodeAsync(code, limit, offset, expand)`                                                         | `GET /v1/medicines/barcode`        | `SearchResult<Medicine>`             |
| `LookupMedicinesAsync(refs, expand)`                                                                        | `POST /v1/medicines/lookup`        | `IReadOnlyList<LookupResult>`        |
| `GetMedicineAsync(reference, expand)`                                                                       | `GET /v1/medicines/{ref}`          | `MedicineDetail`                     |
| `ListManufacturersAsync(limit, cursor, updatedSince)`                                                       | `GET /v1/manufacturers`            | `Page<ManufacturerCard>`             |
| `ListAllManufacturersAsync(limit, updatedSince)`                                                            | `GET /v1/manufacturers`, each page | `IAsyncEnumerable<ManufacturerCard>` |
| `GetManufacturerAsync(id)`                                                                                  | `GET /v1/manufacturers/{id}`       | `Manufacturer`                       |
| `GetImageUrl(file)`                                                                                         | none                               | the picture's address                |
| `GetImageAsync(file)`                                                                                       | `GET /v1/images/{file}`            | the picture's bytes                  |

Every async method takes a `cancellationToken`. Cancelling throws `OperationCanceledException`.

### Short and whole records

Lists and name search give a short record for each medicine, a `MedicineCard`: `Id`, `Uuid`, `ProductName`, `Brand`,
`Strength`, `DosageForm`, `GenericName`, `Manufacturer`, `Price`, `PricePer`, `ProductImage` and `LastUpdated`. Never
show `Price` without `PricePer`. A `ManufacturerCard` has `Id`, `Name`, `MedicineType`, `Medicines` and `UpdatedAt`.

`GetMedicineAsync`, `LookupMedicinesAsync` and `SearchByBarcodeAsync` give whole medicines on every plan. On a paid plan
`ListMedicinesFullAsync`, `ListAllMedicinesFullAsync`, `SearchFullAsync`, `ListManufacturersFullAsync` and
`ListAllManufacturersFullAsync` give whole records. They take the same arguments. A free key gets `403 plan_required`.

A medicine's `Manufacturer` has its `Id` and `Name`; its other properties are `null`. On a paid plan, `expand` set to
`manufacturer` gives the whole manufacturer. It comes after `cancellationToken`, so pass it by name.

```csharp
var whole = await client.SearchFullAsync("napa", expand: "manufacturer");
var one = await client.GetMedicineAsync("MED-012933", expand: "manufacturer");
```

### GetMetaAsync

The account the key belongs to. Use it to check that a key works.

```csharp
var meta = await client.GetMetaAsync();
Console.WriteLine($"{meta.Client}, profile {meta.IdProfile}, {meta.Medicines} medicines, imported {meta.LastImport}");
```

### ListMedicinesAsync

One page of medicines, in the order of their permanent number. `limit` is 1 to 10 (default 10; a bigger number returns 10). `q` keeps only
medicines whose brand, generic or manufacturer starts with those words, or whose ID matches. Three filters combine with
`q` and with each other, and are sent only when set: `generic` lists medicines with that generic name, `form` keeps one
dosage form, and `manufacturer` keeps one manufacturer ID (divisions included). Two more filters come after
`cancellationToken`, so pass them by name: `type` keeps one medicine system (`allopathic`, `homoeopathic`, `herbal`,
`ayurvedic` or `unani`), and `dgdaListed` keeps only medicines on the DGDA register (`true`) or only those not on it
(`false`). Because the filters come before `cancellationToken`, pass the token by name.

```csharp
var page = await client.ListMedicinesAsync(limit: 10, q: "paracetamol");
Console.WriteLine($"{page.Items.Count} of {page.Total}, next: {page.Next}");

var tablets = await client.ListMedicinesAsync(generic: "Paracetamol", form: "Tablet", manufacturer: 42);
```

### ListAllMedicinesAsync

Every medicine, page after page to the end. It takes the same filters as `ListMedicinesAsync`.

```csharp
await foreach (var medicine in client.ListAllMedicinesAsync(limit: 10))
{
    Save(medicine);
}
```

### SearchAsync

The best matches for a person typing a name, best match first. `limit` is 1 to 10 (default 10). There is no cursor.

```csharp
var result = await client.SearchAsync("napa", limit: 10);
Console.WriteLine($"{result.Items.Count} shown, {result.Total} match");
```

`offset` skips that many of the best matches, so `limit: 10, offset: 10` gives matches 11 to 20. The filters are
`form`, `manufacturer`, `type` and `dgdaListed`, as in `ListMedicinesAsync`. Each is sent only when set. They come
after `cancellationToken`, so pass them by name.

```csharp
var next = await client.SearchAsync("napa", limit: 10, offset: 10, form: "Tablet", type: "allopathic", dgdaListed: true);
```

`Medicine.DisplayBrand`, on a whole medicine, is the brand to show people. A card has `Brand`.

### LookupMedicinesAsync

Up to 10 medicines in one call. `refs` are medicine IDs in any profile, old IDs, or UUIDs. The answer has one
`LookupResult` per ref, in the order you sent them: `Ref`, `Medicine` and, when the ref found no single medicine, an
`Error` whose `Code` is `not_found` or `ambiguous` (and `Medicine` is `null`). One bad ref does not fail the call.
Each ref counts as one request against your plan. The call is a read, so it retries like the others. Any other count of
refs makes the API answer `400`.

```csharp
var results = await client.LookupMedicinesAsync(["MED-012933", "MED-000001"]);

foreach (var result in results)
{
    Console.WriteLine(result.Medicine?.ProductName ?? $"{result.Ref}: {result.Error!.Code}");
}
```

### GetMedicineAsync

One medicine, with its monograph. `reference` is the medicine's ID in any profile, an old ID, or its UUID. The answer
always carries the medicine's current ID.

```csharp
var detail = await client.GetMedicineAsync("MED-012933");
Console.WriteLine(detail.Monograph?.Indications);
```

### ListManufacturersAsync, ListAllManufacturersAsync and GetManufacturerAsync

Manufacturers with at least one medicine, in ID order. `ListManufacturersAsync` gives one page (`Items`, `Next`,
`Total`); `limit` is 1 to 10 (default 10) and `updatedSince` keeps only those changed since a time.
`ListAllManufacturersAsync` pages to the end. `GetManufacturerAsync(id)` takes a manufacturer ID
(`medicine.Manufacturer.Id`) and throws `NotFoundException` when there is none.

```csharp
// A medicine carries its manufacturer's ID and name (or null): medicine.Manufacturer?.Name
var manufacturer = await client.GetManufacturerAsync(42);
Console.WriteLine($"{manufacturer.Name}: {manufacturer.Medicines} medicines, licence {manufacturer.Licence}");

await foreach (var m in client.ListAllManufacturersAsync(limit: 10))
{
    Save(m);
}
```

### GetImageUrl and GetImageAsync

`GetImageUrl` builds a picture's address from its file name. `GetImageAsync` downloads the bytes (JPEG, PNG or WebP) and sends no
key. See [Images](#images).

```csharp
var file = "50d858e0985ecc7f60418aaf0cc5ab587f42c2570a884095a9e8ccacd0f6545c.jpg";
var url = client.GetImageUrl(file);
byte[] jpeg = await client.GetImageAsync(file);
```

## Models

The models are `MedicineCard`, `ManufacturerCard`, `Medicine`, `MedicineDetail`, `Monograph`, `Prices`, `Page`, `SearchResult`, `LookupResult`, `Manufacturer` and `Meta`. Property
names are the API's fields in PascalCase: `product_name` is `ProductName`. A value no source gives is `null`. Prices
are `decimal`, in BDT. Fields the API adds later are kept in `AdditionalProperties`.

## Search by barcode

Use `SearchByBarcodeAsync` for exact GTIN lookup. Pass the digits as a string to preserve leading zeroes. The API validates the check digit and returns reviewed package matches only. `limit` is 1 to 10 (default 10), `offset` defaults to 0, and `expand` may be `manufacturer`. `expand` needs a paid plan: a free key gets `403 plan_required`, so leave it out.

```csharp
var result = await client.SearchByBarcodeAsync("036000291452");
```

The result uses the same `items` and `total` shape as medicine search. A match identifies a product/package; it does not verify a particular pack's authenticity, batch, or expiry.

## Paging

`ListMedicinesAsync()` gives one page: `Items`, `Next` and `Total`. Pass `Next` back as `cursor` for the next page.
`Next` is `null` on the last page.

```csharp
string? cursor = null;

do
{
    var page = await client.ListMedicinesAsync(limit: 10, cursor: cursor);

    foreach (var medicine in page.Items)
    {
        Save(medicine);
    }

    cursor = page.Next;
}
while (cursor is not null);
```

`ListAllMedicinesAsync()` does this loop for you. Search has no cursor. Page it with `offset`, or use
`ListAllMedicinesAsync(q: "...")` to read every match.

## Sync

Copy the whole database once, then fetch only what changed.

1. The first sync pages through `ListAllMedicinesAsync()` to the end. Keep the `LastUpdated` of the newest medicine.
2. Each later sync passes that time as `updatedSince` and pages to the end. Medicines come oldest change first.

```csharp
DateTimeOffset? since = LoadLastSync(); // null the first time

await foreach (var medicine in client.ListAllMedicinesAsync(limit: 10, updatedSince: since))
{
    Upsert(medicine.Uuid, medicine);

    if (since is null || medicine.LastUpdated > since)
    {
        since = medicine.LastUpdated;
    }
}

StoreLastSync(since);
```

`updatedSince` is a `DateTimeOffset`. The SDK sends it in UTC to the whole second, like `2026-11-08T09:30:00Z`. It
means "at or after", so the medicine that set the time comes back once more. Store each medicine by its `Uuid`: it
never changes. Medicines are never deleted and IDs are never reused.

## Errors

Every error is an `OushodhException`. It has `Status` (the HTTP status), `Code` (the API's error code) and `Message`.
Match on `Code` or on the type, never on `Message`: the message is for people and may change. When the answer is not
JSON, `Code` is `null` and `Message` is `HTTP <status>`. An error never holds your key.

| Type                        | Status | `Code`                                                                              | Retried             |
| --------------------------- | ------ | ----------------------------------------------------------------------------------- | ------------------- |
| `BadRequestException`       | 400    | `bad_request`, `invalid_cursor`                                                     | no                  |
| `UnauthorizedException`     | 401    | `unauthorized`                                                                      | no                  |
| `PermissionDeniedException` | 403    | `plan_required`, `plan_expired`                                                     | no                  |
| `NotFoundException`         | 404    | `not_found`                                                                         | no                  |
| `OushodhException`          | 413    | `body_too_large`                                                                    | no                  |
| `RateLimitException`        | 429    | `rate_limited`, `quota_exceeded`, `daily_page_limit`, `daily_search_limit`, `sweep_paused`, `daily_limit` | `rate_limited` only |
| `ServerException`           | 5xx    | `internal`, `busy` (503)                                                            | yes                 |
| `ApiConnectionException`    | none   | none: the network failed           | yes                 |
| `ApiTimeoutException`       | none   | none: the request timed out        | yes                 |

```csharp
try
{
    var medicine = await client.GetMedicineAsync("MED-012933");
}
catch (NotFoundException)
{
    // no medicine has that ID
}
catch (PermissionDeniedException error) when (error.Code == "plan_expired")
{
    Console.WriteLine("Renew your plan to read medicines.");
}
catch (RateLimitException error) when (error.Code == "quota_exceeded")
{
    Console.WriteLine($"This month's requests are used up. Try again in {error.RetryAfter}.");
}
```

### Plans

Every plan reads the same medicines: lists, search, lookups by ID, images and `updated_since` sync. Plans differ in
requests a month, requests a minute per key, the number of API keys, and how many production apps the account may have
(Developer 1, Team up to 5, Custom as agreed in writing). The portal enforces the limit and answers `403 app_limit`.

`PermissionDeniedException` with `Code` `plan_required` means the call needs a paid plan: the manufacturer endpoints
and `expand=manufacturer`. With `Code` `plan_expired` it means the account's plan has ended, or a production app's key has
no plan: the free tier runs test apps only.

## Retries and rate limits

Your plan sets how many requests each key may make in a minute (60 a minute on Developer).

An account with no plan is on the free tier: test apps only, one key, 10 requests a minute and 300 a month for the
whole account. On a plan, a test app's keys run at 10 a minute and share the plan's monthly requests.

- Over the minute's limit, the API answers `429 rate_limited`. The `Retry-After` header says how many seconds to wait.
  The SDK waits that long and tries again.
- `429 quota_exceeded` means the month's requests are used up. `Retry-After` runs to the start of next month.
- `429 daily_page_limit`, `daily_search_limit`, `sweep_paused` and `daily_limit` mean a daily cap. `Retry-After` runs to
  midnight in Bangladesh (Asia/Dhaka).
- For those five codes the SDK throws a `RateLimitException` at once and never waits. Its `RetryAfter` holds the time.
- After a `5xx`, a network error or a timeout, the SDK waits a little longer each time (exponential backoff with
  jitter) and tries again.
- It never retries any other `4xx`: they give the same answer every time.

The SDK retries at most `MaxRetries` times (default 2). Every route is a `GET`, so a retry is always safe.

## Configuration

The client takes an `OushodhClientOptions`:

| Option               | Default                   | What it does                                                    |
| -------------------- | ------------------------- | --------------------------------------------------------------- |
| `BaseUrl`            | `https://api.oushodh.dev` | Where the API is.                                               |
| `Timeout`            | 30 seconds                | How long to wait for each request.                              |
| `MaxRetries`         | `2`                       | Retries after a `429 rate_limited`, a `5xx` or a network error. |
| `HttpClient`         | a new `HttpClient`        | Your own `HttpClient`, such as one from `IHttpClientFactory`.   |
| `HttpMessageHandler` | none                      | A handler for a new `HttpClient`, such as a stub in tests.      |

```csharp
using var client = new OushodhClient("oush_...", new OushodhClientOptions
{
    Timeout = TimeSpan.FromSeconds(10),
    MaxRetries = 4,
});
```

The API key comes from the first argument, or from the `OUSHODH_API_KEY` environment variable when you pass none. The
client never disposes an `HttpClient` or a handler you pass in.

### IHttpClientFactory

```csharp
builder.Services.AddHttpClient("oushodh");
builder.Services.AddSingleton(provider => new OushodhClient(
    builder.Configuration["Oushodh:ApiKey"],
    new OushodhClientOptions { HttpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient("oushodh") }));
```

## Images

`ProductImage` is the address of a medicine's picture. When it is under `/v1/images/`, Oushodh keeps the copy and
serves it with no key, so an `<img>` tag can show it. The file never changes, so it can be cached for a year.

```csharp
var url = medicine.ProductImage;

if (url is not null && url.StartsWith(client.GetImageUrl(""), StringComparison.Ordinal))
{
    byte[] jpeg = await client.GetImageAsync(url[(url.LastIndexOf('/') + 1)..]);
}
```

`GetImageAsync` takes the file name, not the address. Any other address belongs to the source, and it can move or be
removed.

## Develop

```sh
dotnet restore
dotnet format --verify-no-changes
dotnet build -warnaserror
dotnet test
```

The tests use a stub `HttpMessageHandler`. They never call the API.

The code is in `src/Oushodh`. `OushodhClient.cs` and `OushodhClientOptions.cs` sit at the top. The models are in
`Models/`, the exceptions in `Exceptions/`, and the HTTP transport, retries and error mapping in `Http/`.

## Release

For maintainers. Set the version in `src/Oushodh/Oushodh.csproj` and `CHANGELOG.md`, then push a `v*` tag. The Release
workflow runs the tests and publishes to NuGet with trusted publishing.

## Links

- API docs: [oushodh.dev/docs](https://oushodh.dev/docs)
- API keys: [app.oushodh.dev](https://app.oushodh.dev)

## License

MIT. See [LICENSE](LICENSE).
