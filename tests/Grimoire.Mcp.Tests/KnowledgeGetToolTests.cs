using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeGetToolTests
{
    [Fact]
    public async Task Get_ExistingId_ReturnsRecordWithHistoryEdgesAndOutcomes()
    {
        await using var session = await McpTestSession.StartAsync();
        var record = await SeedAsync(session);
        session.Clock.UtcNow = session.Clock.UtcNow.AddHours(1);
        await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Id = record.Id,
            Domain = McpTestSession.ClientActor,
            Title = "rewritten fact",
            Body = "body v2",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
        var edge = await session.Knowledge.LinkAsync(new KnowledgeEdgeInput
        {
            FromId = record.Id,
            ToId = (await SeedAsync(session, "sibling", "sibling body")).Id,
            Relation = "supports",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
        await session.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
        {
            RecordId = record.Id,
            Verdict = "Worked",
            Note = "applied once",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);

        var result = await session.Client.CallToolAsync("kn_get", new Dictionary<string, object?>
        {
            ["id"] = record.Id.ToString(),
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("record").GetProperty("id").GetGuid().ShouldBe(record.Id);
        payload.GetProperty("record").GetProperty("title").GetString().ShouldBe("rewritten fact");
        payload.GetProperty("record").GetProperty("body").GetString().ShouldBe("body v2");
        payload.GetProperty("record").GetProperty("version").GetInt32().ShouldBe(2);
        payload.GetProperty("record").GetProperty("workedCount").GetInt32().ShouldBe(1);
        payload.GetProperty("record").GetProperty("failedCount").GetInt32().ShouldBe(0);
        payload.GetProperty("record").GetProperty("lastOutcomeAt").GetString().ShouldNotBeNull();
        payload.GetProperty("versions").GetArrayLength().ShouldBe(1);
        payload.GetProperty("versions")[0].GetProperty("version").GetInt32().ShouldBe(1);
        payload.GetProperty("versions")[0].GetProperty("title").GetString().ShouldBe("original fact");
        payload.GetProperty("edges").EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(edge.Id);
        payload.GetProperty("outcomes").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("verdict").GetString().ShouldBe("Worked");
    }

    [Fact]
    public async Task Get_UnknownId_FailsWithRecordNotFound()
    {
        await using var session = await McpTestSession.StartAsync();
        var ghost = Guid.NewGuid();

        var result = await session.Client.CallToolAsync("kn_get", new Dictionary<string, object?>
        {
            ["id"] = ghost.ToString(),
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        param.ShouldBe("id");
        message.ShouldContain(ghost.ToString());
    }

    [Fact]
    public async Task Get_MalformedId_FailsNamingTheId()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_get", new Dictionary<string, object?>
        {
            ["id"] = "not-a-uuid",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("id");
        message.ShouldContain("not-a-uuid");
        message.ShouldContain("canonical UUID");
    }

    private static async Task<KnowledgeRecord> SeedAsync(
        McpTestSession session,
        string title = "original fact",
        string body = "original body")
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
