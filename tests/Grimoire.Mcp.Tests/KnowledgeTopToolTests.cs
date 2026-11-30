using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeTopToolTests
{
    [Fact]
    public async Task Top_DefaultTome_RanksByConfidenceThenRecency()
    {
        await using var session = await McpTestSession.StartAsync();
        await SeedAsync(session, "confidence low", confidence: 0.3);
        await SeedAsync(session, "confidence high", confidence: 0.9);
        session.Clock.UtcNow = session.Clock.UtcNow.AddHours(2);
        await SeedAsync(session, "confidence middling but fresh", confidence: 0.6);

        var result = await session.Client.CallToolAsync("kn_top", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("tome").GetString().ShouldBe(McpTestSession.ClientActor);
        payload.GetProperty("count").GetInt32().ShouldBe(3);
        payload.GetProperty("records").EnumerateArray()
            .Select(record => record.GetProperty("title").GetString())
            .ShouldBe(["confidence high", "confidence middling but fresh", "confidence low"]);
    }

    [Fact]
    public async Task Top_ExplicitTome_EchoesItAndIgnoresOtherTomes()
    {
        await using var session = await McpTestSession.StartAsync();
        await SeedAsync(session, "caller tome fact", confidence: 0.9);
        var other = await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = "probe-tome",
            Title = "probe tome fact",
            Body = "stored in another tome",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);

        var result = await session.Client.CallToolAsync("kn_top", new Dictionary<string, object?>
        {
            ["tome"] = "probe-tome",
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("tome").GetString().ShouldBe("probe-tome");
        payload.GetProperty("records").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("id").GetGuid().ShouldBe(other.Id);
    }

    [Fact]
    public async Task Top_OutcomedRecord_CarriesAggregatesWhileUntouchedStaysClean()
    {
        await using var session = await McpTestSession.StartAsync();
        var outcomed = await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = "outcomed fact",
            Body = "carries verdicts on the record",
            Confidence = 0.9,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
        await SeedAsync(session, "untouched fact", confidence: 0.4);
        await session.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
        {
            RecordId = outcomed.Id,
            Verdict = "Worked",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
        session.Clock.UtcNow = session.Clock.UtcNow.AddHours(1);
        await session.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
        {
            RecordId = outcomed.Id,
            Verdict = "Failed",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);

        var result = await session.Client.CallToolAsync("kn_top", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var records = result.Payload().GetProperty("records").EnumerateArray().ToList();
        var counted = records.Single(record => record.GetProperty("id").GetGuid() == outcomed.Id);
        counted.GetProperty("workedCount").GetInt32().ShouldBe(1);
        counted.GetProperty("failedCount").GetInt32().ShouldBe(1);
        counted.GetProperty("lastOutcomeAt").GetString().ShouldNotBeNull();
        var clean = records.Single(record => record.GetProperty("id").GetGuid() != outcomed.Id);
        clean.TryGetProperty("workedCount", out _).ShouldBeFalse();
        clean.TryGetProperty("failedCount", out _).ShouldBeFalse();
        clean.TryGetProperty("lastOutcomeAt", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Top_NonPositiveLimit_FailsNamingTheLimit()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_top", new Dictionary<string, object?>
        {
            ["limit"] = 0,
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("limit");
        message.ShouldContain("limit");
    }

    [Fact]
    public async Task Top_InvalidTomeKey_FailsNamingTheTome()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_top", new Dictionary<string, object?>
        {
            ["tome"] = "tome!",
        });

        var (code, _, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("tome");
    }

    private static async Task SeedAsync(McpTestSession session, string title, double confidence = 0.5)
    {
        await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = title,
            Body = $"{title} body",
            Confidence = confidence,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }
}
