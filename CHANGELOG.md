# Changelog

## 0.6.0 (29 Dec, 2026)

- **Breaking.** API 1.20.0. `ListMedicinesAsync`, `ListAllMedicinesAsync` and `SearchAsync` give the new `MedicineCard`,
  and `ListManufacturersAsync` and `ListAllManufacturersAsync` the new `ManufacturerCard`: the short records the API sends
  by default. `Medicine` extends `MedicineCard`.
- **Breaking.** `Page` and `SearchResult` take the type of their items, such as `Page<MedicineCard>`.
  `Page<ManufacturerCard>` replaces `ManufacturerPage`.
- **Breaking.** On `Manufacturer`, `Names`, `DgdaListed`, `Medicines` and `UpdatedAt` can be `null`. A medicine's
  manufacturer has only its ID and name unless you ask for more, so it no longer reads `false` or 0 for what the API did
  not send.
- New `ListMedicinesFullAsync`, `ListAllMedicinesFullAsync`, `SearchFullAsync`, `ListManufacturersFullAsync` and
  `ListAllManufacturersFullAsync` for whole records, on a paid plan.
- The medicine lists, the searches, `GetMedicineAsync` and `LookupMedicinesAsync` take `expand`. `manufacturer` gives the
  whole manufacturer, on a paid plan.
- Docs: `daily_search_limit`: a free or test key reached its searches for the day. It is not retried.
- Docs: the barcode call is in the list of methods, and the README says manufacturers.

How to upgrade: `Brand`, `Strength`, `DosageForm`, `Price`, `PricePer`, `ProductImage` and the IDs are on the card.
For more, get one medicine with `GetMedicineAsync`, or call the `Full` method on a paid plan.

## 0.5.0 (21 Dec, 2026)

- `SearchAsync` takes `offset` to page through the matches, and the filters `form`, `manufacturer`, `type` and `dgdaListed`.
- `ListMedicinesAsync` and `ListAllMedicinesAsync` take `type` and `dgdaListed`.
- `Medicine.DisplayBrand`: the brand to show people. The API has always sent it.
- Docs and comments match the API: free plan 300 requests a month, pages and lookups of at most 10, `403 app_limit`, no Agency plan.
- Document every API error code. `daily_page_limit`, `sweep_paused` and `daily_limit` are not retried, like `quota_exceeded`.
- Add `SearchByBarcodeAsync` for exact GTIN lookup with paging and manufacturer expansion.

## 0.4.0 (2 Dec, 2026)

- **Breaking.** API 1.2.0. `Medicine.Manufacturer` is now the `Manufacturer` object (or `null`), not a string, and
  `Medicine.ManufacturerId` is gone. Migrate: read `medicine.Manufacturer?.Name` and `medicine.Manufacturer?.Id`.

## 0.3.0 (2 Dec, 2026)

- API 1.1.0. New `LookupMedicinesAsync(refs)` (`POST /v1/medicines/lookup`): up to 100 IDs or UUIDs in one call, one
  `LookupResult` each, in the order sent. Each ref counts as one request.
- New `ListManufacturersAsync()`, `ListAllManufacturersAsync()` and `GetManufacturerAsync(id)`, with the models
  `Manufacturer`, `ManufacturerName`, `ManufacturerAbout` and `ManufacturerPage`.
- `ListMedicinesAsync()` and `ListAllMedicinesAsync()` take `generic`, `form` and `manufacturer` filters. Because they
  come before `cancellationToken`, pass the token by name when you call `ListMedicinesAsync` with positional arguments.
- `Medicine.ManufacturerId`.
- The deprecated `plan_limit` error code is gone from the docs and tests.

## 0.2.0 (29 Nov, 2026)

- Removed `Medicine.SourceUrl`. The API no longer sends `source_url`, the page a record was read from.
- Every picture in `product_image` and `images` is one Oushodh keeps, at `/v1/images/<sha256>.<jpg|png|webp>`: a picture can now be PNG or WebP as well as JPEG. The address of a picture at its source is never given.
- `price_source` and each price's and monograph's `source` are `dgda` or `other`.

## 0.1.0 (12 Nov, 2026)

- First version of the .NET SDK for the Oushodh API `/v1`, for .NET 10 and .NET 11.
- `OushodhClient`: `GetMetaAsync()`, `ListMedicinesAsync()`, `ListAllMedicinesAsync()` (an `IAsyncEnumerable` that
  pages to the end), `SearchAsync()`, `GetMedicineAsync()`, `GetImageUrl()` and `GetImageAsync()`.
- Typed models for `Medicine`, `MedicineDetail`, `Monograph`, `Page`, `SearchResult` and `Meta`, with
  source-generated JSON. Unknown fields are kept in `AdditionalProperties`.
- Exceptions by family, each with `Status`, `Code` and `Message`.
- Retries on `429 rate_limited` (honours `Retry-After`), `5xx` and network errors. `429 quota_exceeded` is never
  retried.
