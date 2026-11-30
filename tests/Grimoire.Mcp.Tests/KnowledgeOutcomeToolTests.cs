using Grimoire.Core;
using ModelContextProtocol.Client;

namespace Grimoire.Mcp.Tests;

public sealed class KnowledgeOutcomeToolTests
{
    [Fact]
    public async Task Outcome_ExistingRecord_WritesVerdictWithProvenance()
    {
        await using var session = await McpTestSession.StartAsync();
        var record = await SeedAsync(session);

        var result = await session.Client.CallToolAsync("kn_outcome", new Dictionary<string, object?>
        {
            ["id"] = record.Id.ToString(),
            ["verdict"] = "Worked",
            ["note"] = "applied while shipping the probe",
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("recordId").GetGuid().ShouldBe(record.Id);
        payload.GetProperty("verdict").GetString().ShouldBe("Worked");
        payload.GetProperty("note").GetString().ShouldBe("applied while shipping the probe");
        payload.GetProperty("actor").GetString().ShouldBe(McpTestSession.ClientActor);
        payload.GetProperty("createdAt").GetString().ShouldNotBeNull();

        session.Knowledge.Outcomes.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Outcome_NonexistentRecord_FailsWithNamedError()
    {
        await using var session = await McpTestSession.StartAsync();
        var ghost = Guid.NewGuid();

        var result = await session.Client.CallToolAsync("kn_outcome", new Dictionary<string, object?>
        {
            ["id"] = ghost.ToString(),
            ["verdict"] = "Failed",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        param.ShouldBe("id");
        message.ShouldContain(ghost.ToString());
        message.ShouldContain("Nothing was applied by this call.");
        session.Knowledge.Outcomes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("worked")]
    [InlineData("WORKED")]
    [InlineData("zzz-not-a-verdict")]
    public async Task Outcome_UnknownVerdict_FailsNamingTheAllowedSet(string verdict)
    {
        await using var session = await McpTestSession.StartAsync();
        var record = await SeedAsync(session);

        var result = await session.Client.CallToolAsync("kn_outcome", new Dictionary<string, object?>
        {
            ["id"] = record.Id.ToString(),
            ["verdict"] = verdict,
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("verdict");
        message.ShouldContain($"'{verdict}'");
        message.ShouldContain("case-sensitive", Case.Sensitive);
        foreach (var token in new[] { "Worked", "Failed", "Neutral" })
        {
            message.ShouldContain(token, Case.Sensitive);
        }

        message.ShouldContain("Nothing was applied by this call.");
        session.Knowledge.Outcomes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Outcome_MalformedId_FailsNamingTheId()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("kn_outcome", new Dictionary<string, object?>
        {
            ["id"] = "12345",
            ["verdict"] = "Worked",
        });

        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.InvalidRequest);
        param.ShouldBe("id");
        message.ShouldContain("canonical UUID");
    }

    private static async Task<KnowledgeRecord> SeedAsync(McpTestSession session)
    {
        return await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = "verdict target",
            Body = "the fact the verdict is about",
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }
}
