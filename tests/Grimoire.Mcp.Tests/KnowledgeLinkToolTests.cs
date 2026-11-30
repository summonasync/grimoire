using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeLinkToolTests
{
    [Fact]
    public async Task Link_TwoRecords_WritesEdgeWithProvenance()
    {
        await using var session = await McpTestSession.StartAsync();
        var from = await SeedAsync(session, "from record");
        var to = await SeedAsync(session, "to record");

        var result = await session.Client.CallToolAsync("kn_link", new Dictionary<string, object?>
        {
            ["fromId"] = from.Id.ToString(),
            ["toId"] = to.Id.ToString(),
            ["relation"] = "supports",
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("fromId").GetGuid().ShouldBe(from.Id);
        payload.GetProperty("toId").GetGuid().ShouldBe(to.Id);
        payload.GetProperty("relation").GetString().ShouldBe("supports");
        payload.GetProperty("actor").GetString().ShouldBe(McpTestSession.ClientActor);
        payload.GetProperty("createdAt").GetString().ShouldNotBeNull();

        session.Knowledge.Edges.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Link_SameTripleTwice_ReturnsTheExistingEdge()
    {
        await using var session = await McpTestSession.StartAsync();
        var from = await SeedAsync(session, "from record");
        var to = await SeedAsync(session, "to record");
        var arguments = new Dictionary<string, object?>
        {
            ["fromId"] = from.Id.ToString(),
            ["toId"] = to.Id.ToString(),
            ["relation"] = "supports",
        };

        var first = await session.Client.CallToolAsync("kn_link", arguments);
        var second = await session.Client.CallToolAsync("kn_link", arguments);

        first.ShouldSucceed();
        second.ShouldSucceed();
        second.Payload().GetProperty("id").GetGuid().ShouldBe(first.Payload().GetProperty("id").GetGuid());
        session.Knowledge.Edges.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Link_DanglingEndpoint_FailsWithRecordNotFound()
    {
        await using var session = await McpTestSession.StartAsync();
        var anchor = await SeedAsync(session, "anchor");
        var ghost = Guid.NewGuid();

        var result = await session.Client.CallToolAsync("kn_link", new Dictionary<string, object?>
        {
            ["fromId"] = anchor.Id.ToString(),
            ["toId"] = ghost.ToString(),
            ["relation"] = "supports",
        });

        var (code, message, _) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        message.ShouldContain(ghost.ToString());
        message.ShouldContain("kn_search");
        session.Knowledge.Edges.ShouldBeEmpty();
    }

    [Fact]
    public async Task Link_MalformedFromId_FailsNamingTheParam()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_link", new Dictionary<string, object?>
        {
            ["fromId"] = "zzz",
            ["toId"] = Guid.NewGuid().ToString(),
            ["relation"] = "supports",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("fromId");
        message.ShouldContain("Nothing was applied by this call.");
    }

    private static async Task<KnowledgeRecord> SeedAsync(McpTestSession session, string title)
    {
        return await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = title,
            Body = $"{title} body",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }
}
