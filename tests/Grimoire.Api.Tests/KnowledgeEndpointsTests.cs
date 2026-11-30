using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Grimoire.Api.Contracts;
using Grimoire.Api.Tests.Fakes;
using Grimoire.Core;
using Shouldly;
using Xunit;

namespace Grimoire.Api.Tests;

public class KnowledgeEndpointsTests
{
    [Fact]
    public async Task Upsert_Create_CarriesResolvedProvenance()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge", new
        {
            title = "Dependency pin",
            body = "Microsoft.Data.Sqlite stays on the 10.x line.",
            tome = "dev",
            tags = new[] { "pins" },
            confidence = 0.7,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldNotBeNull();
        var record = await ReadRecord(response);
        record.Domain.ShouldBe("dev");
        record.Title.ShouldBe("Dependency pin");
        record.Actor.Alias.ShouldBe("gorefiend");
        record.Actor.Vendor.ShouldBe("claude");
        record.Version.ShouldBe(1);
        record.Confidence.ShouldBe(0.7);
        record.Tags.ShouldBe(["pins"]);
    }

    [Fact]
    public async Task Upsert_WithoutTome_UsesTheResolvedTome()
    {
        using var factory = GrimoireApiFactory.Create(envTome: "social");

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge", new
        {
            title = "Small talk",
            body = "Keep it short.",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadRecord(response)).Domain.ShouldBe("social");
    }

    [Theory]
    [InlineData("Not Valid!!")]
    [InlineData("___")]
    public async Task Upsert_WithGarbageTome_Returns400(string tome)
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge",
            new { title = "t", body = "b", tome });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_tome");
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    public async Task Upsert_WithConfidenceOutOfRange_Returns400(double confidence)
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge",
            new { title = "t", body = "b", confidence });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_confidence");
    }

    [Fact]
    public async Task Upsert_WithBlankTitle_Returns400()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge",
            new { title = "   ", body = "b" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_knowledge");
    }

    [Fact]
    public async Task Upsert_ExistingId_RewritesAndSnapshotsTheOldVersion()
    {
        using var factory = new GrimoireApiFactory();
        var created = factory.Seed("Original title", "original body", tags: ["pins"]);

        var rewrite = await NewClient(factory).PostAsJsonAsync("/api/knowledge", new
        {
            id = created.Id,
            title = "Rewritten title",
            body = "rewritten body",
            tome = "dev",
        });

        rewrite.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await ReadRecord(rewrite);
        updated.Id.ShouldBe(created.Id);
        updated.Version.ShouldBe(2);
        updated.Title.ShouldBe("Rewritten title");
        (await Detail(NewClient(factory), created.Id)).Versions.Single().Version.ShouldBe(1);
    }

    [Fact]
    public async Task List_ReturnsRecordsNewestFirst()
    {
        using var factory = new GrimoireApiFactory();
        var first = factory.Seed("first", "one");
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = factory.Seed("second", "two");

        var list = await List(NewClient(factory), "/api/knowledge");

        list.Count.ShouldBe(2);
        list.Items.Select(record => record.Id).ShouldBe([second.Id, first.Id]);
    }

    [Fact]
    public async Task List_WithFilters_ReturnsTheMatchingSubset()
    {
        using var factory = new GrimoireApiFactory();
        var pinned = factory.Seed("pinned", "one", domain: "dev", tags: ["pins"]);
        var otherActor = factory.Seed("other actor", "two", domain: "dev", actor: MemoryActor.Human);
        var social = factory.Seed("social fact", "three", domain: "social");

        var tomeList = await List(NewClient(factory), "/api/knowledge?tome=social");
        tomeList.Items.Select(record => record.Id).ShouldBe([social.Id]);

        var tagList = await List(NewClient(factory), "/api/knowledge?tag=pins");
        tagList.Items.Select(record => record.Id).ShouldBe([pinned.Id]);

        var actorList = await List(NewClient(factory), "/api/knowledge?actor=human");
        actorList.Items.Select(record => record.Id).ShouldBe([otherActor.Id]);

        var limited = await List(NewClient(factory), "/api/knowledge?limit=2");
        limited.Count.ShouldBe(2);
    }

    [Fact]
    public async Task List_WithSinceWindow_TightensTheResult()
    {
        using var factory = new GrimoireApiFactory();
        var early = factory.Seed("early", "one");
        factory.Clock.Advance(TimeSpan.FromHours(2));
        var late = factory.Seed("late", "two");
        var since = FakeClock.DefaultStart.AddHours(1).ToString("O");

        var windowed = await List(NewClient(factory), $"/api/knowledge?since={Uri.EscapeDataString(since)}");

        windowed.Items.Select(record => record.Id).ShouldBe([late.Id]);
        early.CreatedAt.ShouldBe(FakeClock.DefaultStart);
    }

    [Fact]
    public async Task List_WithInvalidBound_Returns400()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync("/api/knowledge?since=yesterday");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_since");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("501")]
    public async Task List_WithOutOfRangeLimit_Returns400(string limit)
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync($"/api/knowledge?limit={limit}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_limit");
    }

    [Fact]
    public async Task List_WithNonNumericLimit_FailsBindingWith400()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync("/api/knowledge?limit=not-a-number");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_request");
    }

    [Fact]
    public async Task Top_RanksByConfidenceThenRecency()
    {
        using var factory = new GrimoireApiFactory();
        var low = factory.Seed("low", "one", confidence: 0.2);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var high = factory.Seed("high", "two", confidence: 0.9);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var mid = factory.Seed("mid", "three", confidence: 0.6);

        var response = await NewClient(factory).GetAsync("/api/knowledge/top?tome=dev");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<KnowledgeTopResponse>(TestJson.Options);
        body!.Tome.ShouldBe("dev");
        body.Count.ShouldBe(3);
        body.Items.Select(record => record.Id).ShouldBe([high.Id, mid.Id, low.Id]);
    }

    [Fact]
    public async Task Top_WithLimit_BoundsTheRanking()
    {
        using var factory = new GrimoireApiFactory();
        factory.Seed("low", "one", confidence: 0.2);
        factory.Seed("high", "two", confidence: 0.9);

        var response = await NewClient(factory).GetAsync("/api/knowledge/top?tome=dev&limit=1");

        var body = await response.Content.ReadFromJsonAsync<KnowledgeTopResponse>(TestJson.Options);
        body!.Count.ShouldBe(1);
        body.Items.Single().Title.ShouldBe("high");
    }

    [Fact]
    public async Task Top_WithMissingTome_Returns400()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync("/api/knowledge/top");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_tome");
    }

    [Fact]
    public async Task Search_FindsTitleAndBodyMatchesWithScores()
    {
        using var factory = new GrimoireApiFactory();
        var pinned = factory.Seed("Sqlite pinning", "The WAL journal mode stays on.");
        factory.Seed("Embeddings", "Ollama serves the vectors.");

        var wal = await Search(NewClient(factory), "wal");
        wal.Count.ShouldBe(1);
        wal.Matches.Single().Record.Id.ShouldBe(pinned.Id);
        wal.Query.ShouldBe("wal");

        var ollama = await Search(NewClient(factory), "ollama");
        ollama.Count.ShouldBe(1);
        ollama.Matches.Single().Record.Title.ShouldBe("Embeddings");
    }

    [Fact]
    public async Task Search_WithTomeFilter_KeepsMatchesInsideTheTome()
    {
        using var factory = new GrimoireApiFactory();
        var pinned = factory.Seed("Sqlite pinning", "The WAL journal mode stays on.");
        factory.Seed("Sqlite elsewhere", "WAL again.", domain: "social");

        var matches = await Search(NewClient(factory), "wal", tome: "dev");

        matches.Count.ShouldBe(1);
        matches.Matches.Single().Record.Id.ShouldBe(pinned.Id);
    }

    [Fact]
    public async Task Search_WithBlankQuery_Returns400()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync("/api/knowledge/search?q=");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_query");
    }

    [Fact]
    public async Task Get_ReturnsTheDrillInPayload()
    {
        using var factory = new GrimoireApiFactory();
        var record = factory.Seed("Original", "one");
        await factory.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Id = record.Id,
            Domain = "dev",
            Title = "Rewritten",
            Body = "two",
            Actor = TestKnowledge.Agent,
        }, CancellationToken.None);
        var target = factory.Seed("Target", "three");
        await factory.Knowledge.LinkAsync(new KnowledgeEdgeInput
        {
            FromId = record.Id,
            ToId = target.Id,
            Relation = "supports",
            Actor = TestKnowledge.Agent,
        }, CancellationToken.None);
        await factory.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
        {
            RecordId = record.Id,
            Verdict = "Worked",
            Note = "held up",
            Actor = TestKnowledge.Agent,
        }, CancellationToken.None);

        var detail = await Detail(NewClient(factory), record.Id);

        detail.Record.Id.ShouldBe(record.Id);
        detail.Record.Version.ShouldBe(2);
        detail.Versions.Single().Version.ShouldBe(1);
        detail.Versions.Single().Title.ShouldBe("Original");
        detail.Edges.Single().Relation.ShouldBe("supports");
        detail.Edges.Single().ToId.ShouldBe(target.Id);
        detail.Outcomes.Single().Verdict.ShouldBe("Worked");
        detail.Outcomes.Single().Note.ShouldBe("held up");
    }

    [Fact]
    public async Task Get_Unknown_Returns404()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).GetAsync($"/api/knowledge/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadError(response)).code.ShouldBe("not_found");
    }

    [Fact]
    public async Task Link_CreatesEdgeWithProvenance()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");
        var from = factory.Seed("from", "one");
        var to = factory.Seed("to", "two");

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{from.Id}/link", new
        {
            toId = to.Id,
            relation = "supports",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var detail = await Detail(NewClient(factory), from.Id);
        var edge = detail.Edges.Single();
        edge.FromId.ShouldBe(from.Id);
        edge.ToId.ShouldBe(to.Id);
        edge.Relation.ShouldBe("supports");
        edge.Actor.Alias.ShouldBe("gorefiend");
        edge.Actor.Vendor.ShouldBe("claude");
    }

    [Fact]
    public async Task Link_SameTriple_IsIdempotent()
    {
        using var factory = new GrimoireApiFactory();
        var from = factory.Seed("from", "one");
        var to = factory.Seed("to", "two");
        var client = NewClient(factory);

        await client.PostAsJsonAsync($"/api/knowledge/{from.Id}/link", new { toId = to.Id, relation = "supports" });
        var second = await client.PostAsJsonAsync($"/api/knowledge/{from.Id}/link", new { toId = to.Id, relation = "supports" });

        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Detail(NewClient(factory), from.Id)).Edges.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Link_WithDanglingEndpoint_Returns404()
    {
        using var factory = new GrimoireApiFactory();
        var from = factory.Seed("from", "one");

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{from.Id}/link", new
        {
            toId = Guid.NewGuid(),
            relation = "supports",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadError(response)).code.ShouldBe("not_found");
    }

    [Fact]
    public async Task Link_WithBlankRelation_Returns400()
    {
        using var factory = new GrimoireApiFactory();
        var from = factory.Seed("from", "one");

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{from.Id}/link", new
        {
            toId = from.Id,
            relation = "  ",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_relation");
    }

    [Fact]
    public async Task Outcome_RecordsTheVerdictWithProvenance()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");
        var record = factory.Seed("pinned", "one");

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{record.Id}/outcome", new
        {
            verdict = "worked",
            note = "held up",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var detail = await Detail(NewClient(factory), record.Id);
        var outcome = detail.Outcomes.Single();
        outcome.Verdict.ShouldBe("Worked");
        outcome.Note.ShouldBe("held up");
        outcome.Actor.Alias.ShouldBe("gorefiend");
        outcome.Actor.Vendor.ShouldBe("claude");
    }

    [Fact]
    public async Task Outcome_WithUnknownVerdict_Returns400()
    {
        using var factory = new GrimoireApiFactory();
        var record = factory.Seed("pinned", "one");

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{record.Id}/outcome", new
        {
            verdict = "meh",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_verdict");
    }

    [Fact]
    public async Task Outcome_OnUnknownRecord_Returns404()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync($"/api/knowledge/{Guid.NewGuid()}/outcome", new
        {
            verdict = "worked",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadError(response)).code.ShouldBe("not_found");
    }

    [Fact]
    public async Task Promote_StampsMemoryProvenanceAndKeepsTheMemoryActive()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");
        var content = "Pin Microsoft.Data.Sqlite on the 10.x line.";
        var memory = SeedMemory(factory, content, [1f, 0f]);
        factory.Embeddings.Vectors[$"{content}\n{content}"] = [1f, 0f];

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge/promote", new
        {
            sourceMemoryId = memory.Id,
            tome = "dev",
            tags = new[] { "pins" },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await ReadPromotion(response);
        body.Record.Source.ShouldBe(KnowledgeProvenance.ForMemory(memory.Id));
        body.Record.Title.ShouldBe(content);
        body.Record.Body.ShouldBe(content);
        body.Record.Actor.Alias.ShouldBe("gorefiend");
        body.Tome.ShouldBe("dev");
        body.NearDuplicates.ShouldBeNull();
        factory.Store.Records.Single(stored => stored.Id == memory.Id).Status.ShouldBe(MemoryStatus.Active);
    }

    [Fact]
    public async Task Promote_WithNearDuplicate_WarnsButPersists()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");
        var content = "Pin Microsoft.Data.Sqlite on the 10.x line.";
        var twin = "Pin Microsoft.Data.Sqlite on the 10.x line!";
        var source = SeedMemory(factory, content, [1f, 0f], tome: "dev");
        SeedMemory(factory, twin, [1f, 0f], tome: "dev");
        factory.Embeddings.Vectors[$"{content}\n{content}"] = [1f, 0f];

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge/promote", new
        {
            sourceMemoryId = source.Id,
            tome = "dev",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await ReadPromotion(response);
        var warning = body.NearDuplicates.ShouldNotBeNull().Single();
        warning.MemoryId.ShouldNotBe(source.Id);
        warning.Similarity.ShouldBeGreaterThanOrEqualTo(0.8);
        factory.Store.Records.Where(record => record.Scope == MemoryScope.Project)
            .All(record => record.Status == MemoryStatus.Active).ShouldBeTrue();
    }

    [Fact]
    public async Task Promote_WithoutTome_UsesTheMemoryTome()
    {
        using var factory = GrimoireApiFactory.Create(envActor: "gorefiend+claude");
        var content = "Social circles prefer first names.";
        var memory = SeedMemory(factory, content, [1f, 0f], tome: "social");
        factory.Embeddings.Vectors[$"{content}\n{content}"] = [1f, 0f];

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge/promote", new
        {
            sourceMemoryId = memory.Id,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadPromotion(response)).Tome.ShouldBe("social");
    }

    [Fact]
    public async Task Promote_WithUnknownMemory_Returns404()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge/promote", new
        {
            sourceMemoryId = Guid.NewGuid(),
            tome = "dev",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadError(response)).code.ShouldBe("not_found");
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    public async Task Promote_WithConfidenceOutOfRange_Returns400(double confidence)
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsJsonAsync("/api/knowledge/promote", new
        {
            sourceMemoryId = Guid.NewGuid(),
            confidence,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadError(response)).code.ShouldBe("invalid_confidence");
    }

    [Theory]
    [InlineData("GET", "/api/knowledge", null)]
    [InlineData("GET", "/api/knowledge/top?tome=dev", null)]
    [InlineData("GET", "/api/knowledge/search?q=pin", null)]
    [InlineData("GET", "/api/knowledge/00000000-0000-0000-0000-000000000001", null)]
    [InlineData("POST", "/api/knowledge", """{"title":"t","body":"b"}""")]
    [InlineData("POST", "/api/knowledge/promote", """{"sourceMemoryId":"00000000-0000-0000-0000-000000000001"}""")]
    public async Task KnowledgeRoute_WithHostileHost_RefusedWith400(string method, string path, string? body)
    {
        using var factory = new GrimoireApiFactory();

        var status = (await RawHttpProbe.SendAsync(NewClient(factory).BaseAddress!, method, path, "audit-invalid.example", body: body)).Status;

        status.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("GET", "/api/knowledge", null)]
    [InlineData("GET", "/api/knowledge/top?tome=dev", null)]
    [InlineData("POST", "/api/knowledge", """{"title":"loopback","body":"b"}""")]
    [InlineData("POST", "/api/knowledge/promote", """{"sourceMemoryId":"00000000-0000-0000-0000-000000000001"}""")]
    public async Task KnowledgeRoute_WithLoopbackHost_ServesTheEndpoint(string method, string path, string? body)
    {
        using var factory = new GrimoireApiFactory();

        var status = (await RawHttpProbe.SendAsync(NewClient(factory).BaseAddress!, method, path, "127.0.0.1", body: body)).Status;

        status.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Upsert_WithEvilOrigin_RefusedAndStoreUntouched()
    {
        using var factory = new GrimoireApiFactory();

        var response = await RawHttpProbe.SendAsync(
            NewClient(factory).BaseAddress!,
            "POST",
            "/api/knowledge",
            host: "127.0.0.1",
            origins: ["http://evil.example"],
            body: """{"title":"smuggled","body":"b"}""");

        response.Status.ShouldBe(HttpStatusCode.Forbidden);
        response.Raw.ShouldContain("forbidden_origin");
        (await ListKnowledge(factory)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_WithLoopbackOrigin_ServesTheMutation()
    {
        using var factory = new GrimoireApiFactory();

        var response = await RawHttpProbe.SendAsync(
            NewClient(factory).BaseAddress!,
            "POST",
            "/api/knowledge",
            host: "127.0.0.1",
            origins: ["http://127.0.0.1"],
            body: """{"title":"allowed","body":"b"}""");

        response.Status.ShouldBe(HttpStatusCode.Created);
        (await ListKnowledge(factory)).Single().Title.ShouldBe("allowed");
    }

    [Fact]
    public async Task KnowledgeRoute_WithWrongMethod_Returns405WithAllow()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/knowledge"));

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["GET", "POST"], ignoreOrder: true);
        (await response.Content.ReadAsStringAsync()).ShouldContain("method_not_allowed");
    }

    [Fact]
    public async Task Upsert_WithPlainTextBody_Returns415()
    {
        using var factory = new GrimoireApiFactory();

        var response = await NewClient(factory).PostAsync(
            "/api/knowledge",
            new StringContent("{}", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    private static HttpClient NewClient(GrimoireApiFactory factory) => factory.NewClient();

    private static MemoryRecord SeedMemory(
        GrimoireApiFactory factory,
        string content,
        float[] vector,
        string? tome = null)
    {
        var record = TestMemories.Create(content, tome: tome ?? TomeKey.DefaultTome);
        factory.Store.Seed(record, vector);
        return record;
    }

    private static async Task<KnowledgeListResponse> List(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<KnowledgeListResponse>(TestJson.Options)
            ?? throw new InvalidOperationException("Empty list response.");
    }

    private static async Task<KnowledgeSearchResponse> Search(HttpClient client, string query, string? tome = null)
    {
        var path = $"/api/knowledge/search?q={Uri.EscapeDataString(query)}";
        if (tome is { } scope)
        {
            path += $"&tome={Uri.EscapeDataString(scope)}";
        }

        using var response = await client.GetAsync(path);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<KnowledgeSearchResponse>(TestJson.Options)
            ?? throw new InvalidOperationException("Empty search response.");
    }

    private static async Task<KnowledgeDetailResponse> Detail(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"/api/knowledge/{id}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<KnowledgeDetailResponse>(TestJson.Options)
            ?? throw new InvalidOperationException("Empty detail response.");
    }

    private static async Task<KnowledgeRecord> ReadRecord(HttpResponseMessage response)
    {
        var record = await response.Content.ReadFromJsonAsync<KnowledgeRecord>(TestJson.Options);
        record.ShouldNotBeNull();
        return record;
    }

    private static async Task<PromoteKnowledgeResponse> ReadPromotion(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<PromoteKnowledgeResponse>(TestJson.Options)
        ?? throw new InvalidOperationException("Empty promotion response.");

    private static async Task<IReadOnlyList<KnowledgeRecord>> ListKnowledge(GrimoireApiFactory factory)
    {
        var records = new List<KnowledgeRecord>();
        await foreach (var record in factory.Knowledge.EnumerateAsync(new KnowledgeListQuery(), CancellationToken.None))
        {
            records.Add(record);
        }

        return records;
    }

    private static async Task<(string code, string message)> ReadError(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestJson.Options);
        return (body.GetProperty("error").GetProperty("code").GetString()!,
            body.GetProperty("error").GetProperty("message").GetString()!);
    }
}
