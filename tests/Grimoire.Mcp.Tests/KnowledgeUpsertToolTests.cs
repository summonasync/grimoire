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
