using System.Net;

namespace Oushodh.Tests;

public sealed class ClientTests
{
    private const string Key = "oush_test_123";

    private const string MedicineJson = """
        {
          "id": "MED-012933",
          "uuid": "01a1ba6f-f4d6-7143-ac84-9376f520eef8",
          "brand": "Napa",
          "display_brand": "Napa",
          "category": null,
          "product_name": "Napa 500 mg Tablet",
          "product_image": "https://api.example.test/v1/images/50d858e0985ecc7f60418aaf0cc5ab587f42c2570a884095a9e8ccacd0f6545c.jpg",
          "images": ["https://api.example.test/v1/images/50d858e0985ecc7f60418aaf0cc5ab587f42c2570a884095a9e8ccacd0f6545c.jpg"],
          "unit": "Strip",
          "size": "10 Tablets",
          "price": 1.2,
          "price_per": "unit",
          "price_source": "dgda_price",
          "unit_prices": [{ "size": null, "price": 1.2 }],
          "prices": {
            "currency": "BDT",
            "unit": { "amount": 1.2, "source": "dgda_price" },
            "sizes": [{ "size": "15 gm in Tube Pack", "amount": 110.0, "source": "dgda_price" }],
            "strip": { "amount": 12.0, "units": 10, "source": "dgda_price" },
            "packs": [{ "amount": 120.0, "units": null, "label": "100's pack", "source": "dgda_price" }]
          },
          "description_en": null,
          "description_bn": null,
          "dosage_form": "Tablet",
          "strength": "500 mg",
          "generic_name": "Paracetamol",
          "manufacturer": {
            "id": 42, "name": "A Maker Ltd.",
            "names": [{ "name": "A Maker Unit 2", "role": "division" }],
            "dgda_listed": true, "address": "Dhaka", "licence": "L-1", "licence_bio": null, "licence_non_bio": "L-2",
            "licence_valid_until": "2027", "dgda_status": "Active", "medicine_type": "allopathic",
            "website": "https://maker.example.test",
            "about": { "paragraphs": ["One.", "Two."], "reviewed": false },
            "medicines": 120, "updated_at": "2026-11-09T15:27:34Z"
          },
          "last_updated": "2026-11-09T15:27:34Z",
          "dgda_listed": true,
          "medicine_type": "allopathic"
        }
        """;

    private readonly List<TimeSpan> _sleeps = [];

    private OushodhClient Make(StubHandler handler, int maxRetries = 2, TimeSpan? timeout = null)
    {
        var options = new OushodhClientOptions
        {
            BaseUrl = new Uri("https://api.example.test/"),
            HttpMessageHandler = handler,
            MaxRetries = maxRetries,
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };

        return new OushodhClient(Key, options)
        {
            Sleep = (delay, _) =>
            {
                _sleeps.Add(delay);

                return Task.CompletedTask;
            },
        };
    }

    private static string Error(string code, string message = "Something")
    {
        return $$$"""{"error":{"code":"{{{code}}}","message":"{{{message}}}"}}""";
    }

    private static string PageJson(string next, params string[] ids)
    {
        var items = string.Join(",", ids.Select(id => $$"""{"id":"{{id}}"}"""));

        return $$"""{"items":[{{items}}],"next":{{next}},"total":3}""";
    }

    [Fact]
    public async Task MetaSendsTheKeyAndReadsTheAccount()
    {
        var handler = new StubHandler().Json(
            HttpStatusCode.OK,
            """{"client":"acme","id_profile":"med","medicines":58937,"last_import":"2026-11-09T15:27:40Z","plan":"team"}""");
        using var client = Make(handler);

        var meta = await client.GetMetaAsync(TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);

        Assert.Equal("https://api.example.test/v1/meta", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal(Key, request.Headers.Authorization.Parameter);
        Assert.Equal("oushodh-dotnet/0.6.0", request.Headers.UserAgent.ToString());
        Assert.Equal("acme", meta.Client);
        Assert.Equal("med", meta.IdProfile);
        Assert.Equal(58937, meta.Medicines);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 15, 27, 40, TimeSpan.Zero), meta.LastImport);
        Assert.Equal("team", meta.AdditionalProperties!["plan"].GetString());
    }

    [Fact]
    public async Task ListMedicinesSendsEveryParameter()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);
        var since = new DateTimeOffset(2026, 11, 8, 15, 30, 0, 999, TimeSpan.FromHours(6));

        await client.ListMedicinesAsync(10, "c3Rh+/=", since, "napa 500", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            "/v1/medicines?limit=10&cursor=c3Rh%2B%2F%3D&updated_since=2026-11-08T09%3A30%3A00Z&q=napa%20500",
            handler.Requests[0].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task ListMedicinesSendsNoQueryByDefault()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);

        var page = await client.ListMedicinesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/v1/medicines", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Null(page.Next);
        Assert.Equal(3, page.Total);
    }

    [Fact]
    public async Task ListAllMedicinesPagesToTheEnd()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, PageJson("\"two\"", "A", "B"))
            .Json(HttpStatusCode.OK, PageJson("null", "C"));
        using var client = Make(handler);
        var ids = new List<string>();

        await foreach (var medicine in client.ListAllMedicinesAsync(2, q: "napa", cancellationToken: TestContext.Current.CancellationToken))
        {
            ids.Add(medicine.Id);
        }

        Assert.Equal(["A", "B", "C"], ids);
        Assert.Equal("/v1/medicines?limit=2&q=napa", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("/v1/medicines?limit=2&cursor=two&q=napa", handler.Requests[1].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task ListMedicinesSendsFiltersOnlyWhenSet()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, PageJson("null")).Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);

        await client.ListMedicinesAsync(generic: "Paracetamol", form: "Tablet", manufacturer: 42, cancellationToken: TestContext.Current.CancellationToken);
        await client.ListMedicinesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/v1/medicines?generic=Paracetamol&form=Tablet&manufacturer=42", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("/v1/medicines", handler.Requests[1].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task MedicineReadsTheManufacturerObject()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"total":1}""");
        using var client = Make(handler);

        var result = await client.SearchAsync("napa", cancellationToken: TestContext.Current.CancellationToken);

        var m = result.Items[0].Manufacturer!;
        Assert.Equal(42, m.Id);
        Assert.Equal("A Maker Ltd.", m.Name);
        Assert.Equal("division", Assert.Single(m.Names!).Role);
        Assert.Equal(["One.", "Two."], m.About!.Paragraphs);
    }

    [Fact]
    public async Task MedicineWithNullManufacturerReadsNull()
    {
        var json = System.Text.RegularExpressions.Regex.Replace(MedicineJson, @"""manufacturer"": \{.*?""updated_at"": ""[^""]*""\s*\},", @"""manufacturer"": null,", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.Contains("\"manufacturer\": null", json);
        var handler = new StubHandler().Json(HttpStatusCode.OK, $$"""{"items":[{{json}}],"total":1}""");
        using var client = Make(handler);

        var result = await client.SearchAsync("napa", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Null(result.Items[0].Manufacturer);
    }

    [Fact]
    public async Task LookupPostsTheRefsAndReadsFoundAndMissing()
    {
        var handler = new StubHandler().Json(
            HttpStatusCode.OK,
            $$$"""{"items":[{"ref":"MED-012933","medicine":{{{MedicineJson}}}},{"ref":"nope","medicine":null,"error":{"code":"not_found","message":"No such medicine"}}]}""");
        using var client = Make(handler);

        var results = await client.LookupMedicinesAsync(["MED-012933", "nope"], TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);

        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/medicines/lookup", request.RequestUri!.PathAndQuery);
        Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("""{"refs":["MED-012933","nope"]}""", handler.Bodies[0]);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal(2, results.Count);
        Assert.Equal("Napa", results[0].Medicine!.Brand);
        Assert.Null(results[0].Error);
        Assert.Null(results[1].Medicine);
        Assert.Equal("not_found", results[1].Error!.Code);
        Assert.Equal("No such medicine", results[1].Error!.Message);
    }

    [Fact]
    public async Task LookupRetriesAServerError()
    {
        var handler = new StubHandler().Json(HttpStatusCode.InternalServerError, Error("internal")).Json(HttpStatusCode.OK, """{"items":[]}""");
        using var client = Make(handler);

        var results = await client.LookupMedicinesAsync(["x"], TestContext.Current.CancellationToken);

        Assert.Empty(results);
        Assert.Equal(2, handler.Requests.Count);
    }

    private const string ManufacturerJson = """
        {
          "id": 42, "name": "A Maker Ltd.",
          "names": [{ "name": "A Maker Unit 2", "role": "division" }],
          "dgda_listed": true, "address": "Dhaka", "licence": "L-1", "licence_bio": null, "licence_non_bio": "L-2",
          "licence_valid_until": "2027", "dgda_status": "Active", "medicine_type": "allopathic",
          "website": "https://maker.example.test",
          "about": { "paragraphs": ["One.", "Two."], "reviewed": false },
          "medicines": 120, "updated_at": "2026-11-09T15:27:34Z"
        }
        """;

    [Fact]
    public async Task ListManufacturersSendsParametersAndReadsAPage()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, $$"""{"items":[{{ManufacturerJson}}],"next":"n2","total":9}""");
        using var client = Make(handler);
        var since = new DateTimeOffset(2026, 11, 8, 15, 30, 0, TimeSpan.FromHours(6));

        var page = await client.ListManufacturersAsync(10, "c1", since, TestContext.Current.CancellationToken);

        Assert.Equal("/v1/manufacturers?limit=10&cursor=c1&updated_since=2026-11-08T09%3A30%3A00Z", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("n2", page.Next);
        Assert.Equal(9, page.Total);
        Assert.Equal("A Maker Ltd.", Assert.Single(page.Items).Name);
    }

    [Fact]
    public async Task ListAllManufacturersPagesToTheEnd()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, $$"""{"items":[{{ManufacturerJson}}],"next":"two","total":2}""")
            .Json(HttpStatusCode.OK, $$"""{"items":[{{ManufacturerJson}}],"next":null,"total":2}""");
        using var client = Make(handler);
        var count = 0;

        await foreach (var _ in client.ListAllManufacturersAsync(1, cancellationToken: TestContext.Current.CancellationToken))
        {
            count++;
        }

        Assert.Equal(2, count);
        Assert.Equal("/v1/manufacturers?limit=1&cursor=two", handler.Requests[1].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task GetManufacturerReadsEveryField()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, ManufacturerJson);
        using var client = Make(handler);

        var m = await client.GetManufacturerAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("/v1/manufacturers/42", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal(42, m.Id);
        Assert.Equal("division", Assert.Single(m.Names!).Role);
        Assert.True(m.DgdaListed);
        Assert.Equal("L-2", m.LicenceNonBio);
        Assert.Null(m.LicenceBio);
        Assert.Equal(["One.", "Two."], m.About!.Paragraphs);
        Assert.False(m.About.Reviewed);
        Assert.Equal(120, m.Medicines);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 15, 27, 34, TimeSpan.Zero), m.UpdatedAt);
    }

    [Fact]
    public async Task GetManufacturerThrowsNotFound()
    {
        var handler = new StubHandler().Json(HttpStatusCode.NotFound, Error("not_found"));
        using var client = Make(handler);

        await Assert.ThrowsAsync<NotFoundException>(() => client.GetManufacturerAsync(1, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SearchSendsQueryAndLimit()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"total":41}""");
        using var client = Make(handler);

        var result = await client.SearchAsync("napa 500", 5, TestContext.Current.CancellationToken);

        Assert.Equal("/v1/medicines/search?q=napa%20500&limit=5", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal(41, result.Total);
        Assert.Equal("Napa 500 mg Tablet", Assert.Single(result.Items).ProductName);
    }

    [Fact]
    public async Task SearchSendsOffsetAndTheFiltersOnlyWhenSet()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, """{"items":[],"total":0}""")
            .Json(HttpStatusCode.OK, """{"items":[],"total":0}""");
        using var client = Make(handler);
        var ct = TestContext.Current.CancellationToken;

        await client.SearchAsync("napa", 10, ct, offset: 20, form: "Tablet", manufacturer: 42, type: "allopathic", dgdaListed: false);
        await client.SearchAsync("napa", cancellationToken: ct);

        Assert.Equal(
            "/v1/medicines/search?q=napa&limit=10&offset=20&form=Tablet&manufacturer=42&type=allopathic&dgda_listed=false",
            handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("/v1/medicines/search?q=napa", handler.Requests[1].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task ListMedicinesSendsTypeAndDgdaListed()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);

        await client.ListMedicinesAsync(cancellationToken: TestContext.Current.CancellationToken, type: "herbal", dgdaListed: true);

        Assert.Equal("/v1/medicines?type=herbal&dgda_listed=true", handler.Requests[0].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task DisplayBrandIsReadWhenPresentNullOrAbsent()
    {
        var nulled = MedicineJson.Replace("\"display_brand\": \"Napa\"", "\"display_brand\": null");
        var absent = System.Text.RegularExpressions.Regex.Replace(MedicineJson, "\\s*\"display_brand\": \"Napa\",", "");
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"total":1}""")
            .Json(HttpStatusCode.OK, $$"""{"items":[{{nulled}}],"total":1}""")
            .Json(HttpStatusCode.OK, $$"""{"items":[{{absent}}],"total":1}""");
        using var client = Make(handler);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal("Napa", (await client.SearchFullAsync("napa", cancellationToken: ct)).Items[0].DisplayBrand);
        Assert.Null((await client.SearchFullAsync("napa", cancellationToken: ct)).Items[0].DisplayBrand);
        Assert.Null((await client.SearchFullAsync("napa", cancellationToken: ct)).Items[0].DisplayBrand);
    }

    private const string CardJson = """
        {
          "id": "MED-012933",
          "uuid": "01a1ba6f-f4d6-7143-ac84-9376f520eef8",
          "product_name": "Napa 500 mg Tablet",
          "brand": "Napa",
          "strength": "500 mg",
          "generic_name": "Paracetamol",
          "manufacturer": { "id": 42, "name": "A Maker Ltd." },
          "price": 1.2,
          "price_per": "unit",
          "product_image": null,
          "last_updated": "2026-11-09T15:27:34Z"
        }
        """;

    [Fact]
    public async Task ListsAndSearchReadCardsAndWholeRecords()
    {
        var json = $$"""{"items":[{{CardJson}},{{MedicineJson}}],"next":null,"total":2}""";
        var handler = new StubHandler().Json(HttpStatusCode.OK, json).Json(HttpStatusCode.OK, json);
        using var client = Make(handler);
        var ct = TestContext.Current.CancellationToken;

        var listed = (await client.ListMedicinesAsync(cancellationToken: ct)).Items;
        var found = (await client.SearchAsync("napa", cancellationToken: ct)).Items;

        foreach (var items in new[] { listed, found })
        {
            Assert.Equal("Napa", items[0].Brand);
            Assert.Equal("500 mg", items[0].Strength);
            Assert.Equal(1.2m, items[0].Price);
            Assert.Equal("unit", items[0].PricePer);
            Assert.Null(items[0].ProductImage);
            // The card above leaves dosage_form out.
            Assert.Null(items[0].DosageForm);
            Assert.Equal("Tablet", items[1].DosageForm);
            Assert.Equal("Strip", items[1].AdditionalProperties!["unit"].GetString());
        }

        Assert.Equal("/v1/medicines", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("/v1/medicines/search?q=napa", handler.Requests[1].RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task AShortManufacturerHasNoFalseDefaults()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, CardJson);
        using var client = Make(handler);

        var m = (await client.GetMedicineAsync("MED-012933", TestContext.Current.CancellationToken)).Manufacturer!;

        Assert.Equal(42, m.Id);
        Assert.Equal("A Maker Ltd.", m.Name);
        Assert.Null(m.DgdaListed);
        Assert.Null(m.Medicines);
        Assert.Null(m.Names);
        Assert.Null(m.UpdatedAt);
    }

    [Fact]
    public async Task ManufacturerListsReadCards()
    {
        var handler = new StubHandler().Json(
            HttpStatusCode.OK,
            """{"items":[{"id":42,"name":"A Maker Ltd.","medicine_type":null,"medicines":120,"updated_at":"2026-11-09T15:27:34Z"}],"next":null,"total":1}""");
        using var client = Make(handler);

        var card = Assert.Single((await client.ListManufacturersAsync(cancellationToken: TestContext.Current.CancellationToken)).Items);

        Assert.Equal("/v1/manufacturers", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal(120, card.Medicines);
        Assert.Null(card.MedicineType);
    }

    [Fact]
    public async Task FullListsAskForWholeRecordsOnEveryPage()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"next":"two","total":2}""")
            .Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"next":null,"total":2}""")
            .Json(HttpStatusCode.OK, $$"""{"items":[{{ManufacturerJson}}],"next":"two","total":1}""")
            .Json(HttpStatusCode.OK, """{"items":[],"next":null,"total":1}""");
        using var client = Make(handler);
        var ct = TestContext.Current.CancellationToken;

        await foreach (var medicine in client.ListAllMedicinesFullAsync(cancellationToken: ct))
        {
            Assert.True(medicine.DgdaListed);
        }

        await foreach (var manufacturer in client.ListAllManufacturersFullAsync(cancellationToken: ct))
        {
            Assert.Equal("L-1", manufacturer.Licence);
        }

        Assert.Equal(
            ["/v1/medicines?view=full", "/v1/medicines?cursor=two&view=full", "/v1/manufacturers?view=full", "/v1/manufacturers?cursor=two&view=full"],
            handler.Requests.Select(request => request.RequestUri!.PathAndQuery));
    }

    [Fact]
    public async Task ExpandIsSentOnSearchListGetAndLookup()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.OK, """{"items":[],"total":0}""")
            .Json(HttpStatusCode.OK, PageJson("null"))
            .Json(HttpStatusCode.OK, MedicineJson)
            .Json(HttpStatusCode.OK, """{"items":[]}""");
        using var client = Make(handler);
        var ct = TestContext.Current.CancellationToken;

        await client.SearchFullAsync("napa", cancellationToken: ct, expand: "manufacturer");
        await client.ListMedicinesAsync(cancellationToken: ct, expand: "manufacturer");
        await client.GetMedicineAsync("MED-1", ct, expand: "manufacturer");
        await client.LookupMedicinesAsync(["MED-1"], ct, expand: "manufacturer");

        Assert.Equal(
            ["/v1/medicines/search?q=napa&expand=manufacturer&view=full", "/v1/medicines?expand=manufacturer", "/v1/medicines/MED-1?expand=manufacturer", "/v1/medicines/lookup?expand=manufacturer"],
            handler.Requests.Select(request => request.RequestUri!.PathAndQuery));
    }

    [Fact]
    public async Task SearchByBarcodeSendsCodeAndOptions()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, $$"""{"items":[{{MedicineJson}}],"total":1}""");
        using var client = Make(handler);

        var result = await client.SearchByBarcodeAsync(
            "036000291452", 5, 10, "manufacturer", TestContext.Current.CancellationToken);

        Assert.Equal("/v1/medicines/barcode?code=036000291452&limit=5&offset=10&expand=manufacturer", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task GetMedicineEscapesTheRefAndReadsEveryField()
    {
        var detail = MedicineJson.TrimEnd().TrimEnd('}')
            + """, "monograph": {"source":"text","indications":"Fever","composition":null,"pharmacology":null,"dosage":null,"interactions":null,"contraindications":null,"side_effects":null,"pregnancy_lactation":"Safe","precautions":null,"overdose":null,"storage":null}, "new_field": 7}""";
        var handler = new StubHandler().Json(HttpStatusCode.OK, detail);
        using var client = Make(handler);

        var medicine = await client.GetMedicineAsync("MED 01/2?x", TestContext.Current.CancellationToken);

        Assert.Equal("/v1/medicines/MED%2001%2F2%3Fx", handler.Requests[0].RequestUri!.PathAndQuery);
        Assert.Equal("MED-012933", medicine.Id);
        Assert.Null(medicine.Category);
        Assert.Equal(1.2m, medicine.Price);
        Assert.Null(Assert.Single(medicine.UnitPrices).Size);
        Assert.Equal("BDT", medicine.Prices.Currency);
        Assert.Equal(1.2m, medicine.Prices.Unit!.Amount);
        Assert.Equal(110.0m, Assert.Single(medicine.Prices.Sizes).Amount);
        Assert.Equal(10, medicine.Prices.Strip!.Units);
        Assert.Null(Assert.Single(medicine.Prices.Packs).Units);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 15, 27, 34, TimeSpan.Zero), medicine.LastUpdated);
        Assert.True(medicine.DgdaListed);
        Assert.Equal("allopathic", medicine.MedicineType);
        Assert.Equal("Fever", medicine.Monograph!.Indications);
        Assert.Equal("Safe", medicine.Monograph.PregnancyLactation);
        Assert.Equal(7, medicine.AdditionalProperties!["new_field"].GetInt32());
    }

    [Fact]
    public async Task GetMedicineReadsANullMonograph()
    {
        var handler = new StubHandler().Json(HttpStatusCode.OK, MedicineJson.TrimEnd().TrimEnd('}') + """, "monograph": null}""");
        using var client = Make(handler);

        var medicine = await client.GetMedicineAsync("MED-012933", TestContext.Current.CancellationToken);

        Assert.Null(medicine.Monograph);
    }

    [Fact]
    public async Task ImagesNeedNoKey()
    {
        const string file = "50d858e0985ecc7f60418aaf0cc5ab587f42c2570a884095a9e8ccacd0f6545c.jpg";
        var handler = new StubHandler().Answer((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0xFF, 0xD8, 0xFF]) }));
        using var client = Make(handler);

        var bytes = await client.GetImageAsync(file, TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);

        Assert.Equal([0xFF, 0xD8, 0xFF], bytes);
        Assert.Equal($"/v1/images/{file}", request.RequestUri!.PathAndQuery);
        Assert.Null(request.Headers.Authorization);
        Assert.Equal($"https://api.example.test/v1/images/{file}", client.GetImageUrl(file));
        Assert.Equal("https://api.example.test/v1/images/a%2Fb.jpg", client.GetImageUrl("a/b.jpg"));
    }

    [Fact]
    public async Task AMissingImageIsNotFound()
    {
        var handler = new StubHandler().Json(HttpStatusCode.NotFound, Error("not_found", "No such picture"));
        using var client = Make(handler);

        var error = await Assert.ThrowsAsync<NotFoundException>(() => client.GetImageAsync("x.jpg", TestContext.Current.CancellationToken));

        Assert.Equal("not_found", error.Code);
    }

    [Theory]
    [InlineData(400, "bad_request", typeof(BadRequestException))]
    [InlineData(401, "unauthorized", typeof(UnauthorizedException))]
    [InlineData(403, "plan_expired", typeof(PermissionDeniedException))]
    [InlineData(403, "plan_required", typeof(PermissionDeniedException))]
    [InlineData(400, "invalid_cursor", typeof(BadRequestException))]
    [InlineData(413, "body_too_large", typeof(OushodhException))]
    [InlineData(503, "busy", typeof(ServerException))]
    [InlineData(404, "not_found", typeof(NotFoundException))]
    [InlineData(429, "quota_exceeded", typeof(RateLimitException))]
    [InlineData(500, "internal", typeof(ServerException))]
    [InlineData(409, "conflict", typeof(OushodhException))]
    public async Task EachStatusThrowsItsFamily(int status, string code, Type type)
    {
        var handler = new StubHandler().Json((HttpStatusCode)status, Error(code, "For people"));
        using var client = Make(handler, maxRetries: 0);

        var error = await Assert.ThrowsAnyAsync<OushodhException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.IsType(type, error);
        Assert.Equal(status, error.Status);
        Assert.Equal(code, error.Code);
        Assert.Equal("For people", error.Message);
    }

    [Fact]
    public async Task ABodyThatIsNotJsonHasNoCode()
    {
        var handler = new StubHandler().Answer((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>bad gateway</html>") }));
        using var client = Make(handler, maxRetries: 0);

        var error = await Assert.ThrowsAsync<ServerException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.Null(error.Code);
        Assert.Equal(502, error.Status);
        Assert.Equal("HTTP 502", error.Message);
    }

    [Fact]
    public async Task RateLimitedWaitsForRetryAfter()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.TooManyRequests, Error("rate_limited"), response => response.Headers.Add("Retry-After", "7"))
            .Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);

        await client.ListMedicinesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal([TimeSpan.FromSeconds(7)], _sleeps);
    }

    [Theory]
    [InlineData("quota_exceeded")]
    [InlineData("daily_page_limit")]
    [InlineData("daily_search_limit")]
    [InlineData("sweep_paused")]
    [InlineData("daily_limit")]
    public async Task LongWaitLimitsAreNeverRetried(string code)
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.TooManyRequests, Error(code), response => response.Headers.Add("Retry-After", "86400"));
        using var client = Make(handler);

        var error = await Assert.ThrowsAsync<RateLimitException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.Single(handler.Requests);
        Assert.Empty(_sleeps);
        Assert.Equal(code, error.Code);
        Assert.Equal(TimeSpan.FromDays(1), error.RetryAfter);
    }

    [Fact]
    public async Task AServerErrorIsRetriedThenSucceeds()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.InternalServerError, Error("internal"))
            .Json(HttpStatusCode.ServiceUnavailable, "oops")
            .Json(HttpStatusCode.OK, PageJson("null"));
        using var client = Make(handler);

        await client.ListMedicinesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal(2, _sleeps.Count);
        Assert.InRange(_sleeps[0], TimeSpan.FromSeconds(0.25), TimeSpan.FromSeconds(0.5));
        Assert.InRange(_sleeps[1], TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task RetriesStopAtMaxRetries()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.InternalServerError, Error("internal"))
            .Json(HttpStatusCode.InternalServerError, Error("internal"))
            .Json(HttpStatusCode.InternalServerError, Error("internal"));
        using var client = Make(handler, maxRetries: 2);

        await Assert.ThrowsAsync<ServerException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task NotFoundIsNeverRetried()
    {
        var handler = new StubHandler().Json(HttpStatusCode.NotFound, Error("not_found"));
        using var client = Make(handler);

        await Assert.ThrowsAsync<NotFoundException>(() => client.GetMedicineAsync("MED-0", TestContext.Current.CancellationToken));

        Assert.Single(handler.Requests);
        Assert.Empty(_sleeps);
    }

    [Fact]
    public async Task ANetworkErrorIsRetriedThenThrown()
    {
        var handler = new StubHandler()
            .Answer((_, _) => throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host"))
            .Answer((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, "Refused"));
        using var client = Make(handler, maxRetries: 1);

        var error = await Assert.ThrowsAsync<ApiConnectionException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.Equal(2, handler.Requests.Count);
        Assert.Null(error.Status);
        Assert.Null(error.Code);
        Assert.Equal("Could not reach the API: ConnectionError", error.Message);
    }

    [Fact]
    public async Task ASlowAnswerTimesOut()
    {
        var handler = new StubHandler().Answer(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);

            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = Make(handler, maxRetries: 0, timeout: TimeSpan.FromMilliseconds(50));

        var error = await Assert.ThrowsAsync<ApiTimeoutException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken));

        Assert.Null(error.Status);
    }

    [Fact]
    public async Task CancellingThrowsOperationCanceled()
    {
        using var cancel = new CancellationTokenSource();
        var handler = new StubHandler().Answer(async (_, token) =>
        {
            await cancel.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(30), token);

            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = Make(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetMetaAsync(cancel.Token));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task TheKeyNeverAppearsInAnError()
    {
        var handler = new StubHandler()
            .Json(HttpStatusCode.Unauthorized, Error("unauthorized", "A valid API key is required"))
            .Json(HttpStatusCode.TooManyRequests, "not json")
            .Answer((_, _) => throw new HttpRequestException("Refused"));
        using var client = Make(handler, maxRetries: 0);
        var errors = new List<Exception>
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken)),
            await Assert.ThrowsAsync<RateLimitException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken)),
            await Assert.ThrowsAsync<ApiConnectionException>(() => client.GetMetaAsync(TestContext.Current.CancellationToken)),
        };

        foreach (var error in errors)
        {
            Assert.DoesNotContain(Key, error.ToString());
        }

        Assert.DoesNotContain(Key, client.ToString());
    }
}
