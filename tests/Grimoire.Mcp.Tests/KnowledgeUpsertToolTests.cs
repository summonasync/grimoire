using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeUpsertToolTests
{
    [Fact]
    public async Task Upsert_WithoutId_CreatesVersionOneWithProvenance()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "Loopback rule",
            ["body"] = "The HTTP face binds 127.0.0.1 only.",
            ["tome"] = "probe-tome",
            ["tags"] = new[] { "security" },
            ["source"] = "memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70",
            ["confidence"] = 0.8,
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        var id = payload.GetProperty("id").GetGuid();
        id.ShouldNotBe(Guid.Empty);
        payload.GetProperty("tome").GetString().ShouldBe("probe-tome");
        payload.GetProperty("title").GetString().ShouldBe("Loopback rule");
        payload.GetProperty("version").GetInt32().ShouldBe(1);
        payload.GetProperty("confidence").GetDouble().ShouldBe(0.8);
        payload.GetProperty("actor").GetString().ShouldBe(McpTestSession.ClientActor);
        payload.GetProperty("createdAt").GetString().ShouldNotBeNull();
        payload.GetProperty("updatedAt").GetString().ShouldNotBeNull();
        payload.TryGetProperty("nearDuplicates", out _).ShouldBeFalse(
            "the near-duplicate warning lands with the promote path - today the field stays absent");

        var stored = await session.Knowledge.GetAsync(id, CancellationToken.None);
        stored.ShouldNotBeNull();
        stored.Source.ShouldBe("memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70");
        stored.Tags.ShouldBe(["security"]);
    }

    [Fact]
    public async Task Upsert_WithId_RewritesBumpsVersionAndKeepsHistory()
    {
        await using var session = await McpTestSession.StartAsync();
        var created = await SeedAsync(session);

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["id"] = created.Id.ToString(),
            ["title"] = "rewritten fact",
            ["body"] = "the rewrite",
            ["tome"] = McpTestSession.ClientActor,
        });

        result.ShouldSucceed();
        result.Payload().GetProperty("version").GetInt32().ShouldBe(2);

        var versions = await session.Knowledge.GetVersionsAsync(created.Id, CancellationToken.None);
        versions.ShouldHaveSingleItem().Title.ShouldBe("original fact");
    }

    [Fact]
    public async Task Upsert_MissingId_FailsWithRecordNotFoundAndNothingApplied()
    {
        await using var session = await McpTestSession.StartAsync();
        var ghost = Guid.NewGuid();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["id"] = ghost.ToString(),
            ["title"] = "never lands",
            ["body"] = "rejected rewrite",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        param.ShouldBe("id");
        message.ShouldContain(ghost.ToString());
        message.ShouldContain("Nothing was applied by this call.");
    }

    [Fact]
    public async Task Upsert_BlankTitle_FailsNamingTheTitle()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = " ",
            ["body"] = "body",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("title");
        message.ShouldContain("Nothing was applied by this call.");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_ConfidenceOutOfRange_FailsNamingTheConfidence()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "t",
            ["body"] = "b",
            ["confidence"] = 1.5,
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("confidence");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_MalformedId_FailsNamingTheId()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["id"] = "0000",
            ["title"] = "t",
            ["body"] = "b",
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("id");
    }

    [Fact]
    public async Task Upsert_InvalidTomeKey_FailsNamingTheTome()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "t",
            ["body"] = "b",
            ["tome"] = "Probe Tome!",
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("tome");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_WithSourceMemoryId_PromotesWithProvenanceAndNearDuplicates()
    {
        await using var session = await McpTestSession.StartAsync();
        var source = await SeedMemoryAsync(session, "the promote probe fact", [0f, 1f, 0f]);
        var near = await SeedMemoryAsync(session, "the promote near duplicate", [0.9f, 0.43589f, 0f]);
        session.Embeddings.Register("Loopback rule\nThe HTTP face binds 127.0.0.1 only.", [1f, 0f, 0f]);

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "Loopback rule",
            ["body"] = "The HTTP face binds 127.0.0.1 only.",
            ["tome"] = "probe-tome",
            ["sourceMemoryId"] = source.Id.ToString(),
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("tome").GetString().ShouldBe("probe-tome");
        var nearDuplicates = payload.GetProperty("nearDuplicates");
        nearDuplicates.GetArrayLength().ShouldBe(1);
        nearDuplicates[0].GetProperty("memoryId").GetGuid().ShouldBe(near.Id);
        nearDuplicates[0].GetProperty("similarity").GetDouble().ShouldBe(0.9, 0.001);
        nearDuplicates[0].GetProperty("snippet").GetString().ShouldBe("the promote near duplicate");

        var stored = payload.GetProperty("id").GetGuid();
        var record = await session.Knowledge.GetAsync(stored, CancellationToken.None);
        record.ShouldNotBeNull();
        record.Source.ShouldBe($"memory://{source.Id}");
    }

    [Fact]
    public async Task Upsert_WithSourceMemoryId_LeavesTheSourceMemoryActive()
    {
        await using var session = await McpTestSession.StartAsync();
        var source = await SeedMemoryAsync(session, "the promote probe fact", [0f, 1f, 0f]);
        session.Embeddings.Register("Loopback rule\nThe HTTP face binds 127.0.0.1 only.", [1f, 0f, 0f]);

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "Loopback rule",
            ["body"] = "The HTTP face binds 127.0.0.1 only.",
            ["tome"] = "probe-tome",
            ["sourceMemoryId"] = source.Id.ToString(),
        });

        result.ShouldSucceed();
        var after = await session.Store.GetAsync(source.Id, CancellationToken.None);
        after.ShouldNotBeNull();
        after.Status.ShouldBe(MemoryStatus.Active);
        after.TombstoneReason.ShouldBeNull();
    }

    [Fact]
    public async Task Upsert_MissingSourceMemoryId_FailsWithRecordNotFoundNamingTheParameter()
    {
        await using var session = await McpTestSession.StartAsync();
        var ghost = Guid.NewGuid();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "never lands",
            ["body"] = "the source is gone",
            ["sourceMemoryId"] = ghost.ToString(),
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        param.ShouldBe("sourceMemoryId");
        message.ShouldContain(ghost.ToString());
        message.ShouldContain("Nothing was applied by this call.");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_MalformedSourceMemoryId_FailsNamingTheParameter()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "t",
            ["body"] = "b",
            ["sourceMemoryId"] = "0000",
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("sourceMemoryId");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Upsert_SourceMemoryIdWithId_IsRejectedAsParamConflict()
    {
        await using var session = await McpTestSession.StartAsync();
        var source = await SeedMemoryAsync(session, "the promote probe fact", [0f, 1f, 0f]);
        var created = await SeedAsync(session);

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "t",
            ["body"] = "b",
            ["id"] = created.Id.ToString(),
            ["sourceMemoryId"] = source.Id.ToString(),
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.ParamConflict);
        param.ShouldBe("sourceMemoryId");
        session.Knowledge.Records.ShouldHaveSingleItem().Id.ShouldBe(created.Id);
    }

    [Fact]
    public async Task Upsert_SourceMemoryIdWithSource_IsRejectedAsParamConflict()
    {
        await using var session = await McpTestSession.StartAsync();
        var source = await SeedMemoryAsync(session, "the promote probe fact", [0f, 1f, 0f]);

        var result = await session.Client.CallToolAsync("kn_upsert", new Dictionary<string, object?>
        {
            ["title"] = "t",
            ["body"] = "b",
            ["source"] = "memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70",
            ["sourceMemoryId"] = source.Id.ToString(),
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.ParamConflict);
        param.ShouldBe("source");
        session.Knowledge.Records.ShouldBeEmpty();
    }

    private static async Task<MemoryRecord> SeedMemoryAsync(McpTestSession session, string content, float[] vector)
    {
        var record = new MemoryRecord
        {
            Id = Guid.NewGuid(),
            Content = content,
            Scope = MemoryScope.Project,
            Kind = MemoryKind.Fact,
            Actor = MemoryActor.Human,
            Tome = "probe-tome",
            CreatedAt = session.Clock.UtcNow,
            LastAccessedAt = session.Clock.UtcNow,
        };
        await session.Store.UpsertAsync(record, vector, CancellationToken.None);
        return record;
    }

    private static async Task<KnowledgeRecord> SeedAsync(McpTestSession session)
    {
        return await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = "original fact",
            Body = "original body",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }
}
