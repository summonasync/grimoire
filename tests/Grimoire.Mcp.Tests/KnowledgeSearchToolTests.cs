using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeSearchToolTests
{
    [Fact]
    public async Task Search_TermAcrossTitleAndBody_RanksAndEchoesTome()
    {
        await using var session = await McpTestSession.StartAsync();
        var titleHit = await SeedAsync(session, "Loopback bind", "Unrelated body");
        var bodyHit = await SeedAsync(session, "Unrelated title", "The loopback interface is the boundary");

        var result = await session.Client.CallToolAsync("kn_search", new Dictionary<string, object?>
        {
            ["query"] = "loopback",
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("tome").GetString().ShouldBe(McpTestSession.ClientActor);
        payload.GetProperty("count").GetInt32().ShouldBe(2);
        payload.GetProperty("matches").EnumerateArray()
            .Select(match => match.GetProperty("id").GetGuid())
            .ShouldBe([titleHit.Id, bodyHit.Id], true);
        payload.GetProperty("matches")[0].GetProperty("score").GetDouble().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Search_NonMatchingText_ReturnsEmptyMatches()
    {
        await using var session = await McpTestSession.StartAsync();
        await SeedAsync(session, "Sqlite store", "records and edges");

        var result = await session.Client.CallToolAsync("kn_search", new Dictionary<string, object?>
        {
            ["query"] = "quantum entanglement",
        });

        result.ShouldSucceed();
        result.Payload().GetProperty("count").GetInt32().ShouldBe(0);
        result.Payload().GetProperty("matches").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Search_OtherTome_IsInvisible()
    {
        await using var session = await McpTestSession.StartAsync();
        await SeedAsync(session, "Loopback bind", "loopback body");
        await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = "probe-tome",
            Title = "Foreign loopback note",
            Body = "loopback in another tome",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);

        var result = await session.Client.CallToolAsync("kn_search", new Dictionary<string, object?>
        {
            ["query"] = "loopback",
            ["tome"] = "probe-tome",
        });

        result.ShouldSucceed();
        result.Payload().GetProperty("matches").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("title").GetString().ShouldBe("Foreign loopback note");
    }

    [Fact]
    public async Task Search_BlankQuery_FailsNamingTheQuery()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_search", new Dictionary<string, object?>
        {
            ["query"] = "   ",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("query");
        message.ShouldContain("query");
    }

    [Fact]
    public async Task Search_NonPositiveLimit_FailsNamingTheLimit()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_search", new Dictionary<string, object?>
        {
            ["query"] = "loopback",
            ["limit"] = -1,
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("limit");
    }

    private static async Task<KnowledgeRecord> SeedAsync(McpTestSession session, string title, string body)
    {
        return await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = title,
            Body = body,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }
}
