using Grimoire.Core;

namespace Grimoire.Mcp.Tests;

public sealed class CompactCandidatesToolTests
{
    [Fact]
    public async Task CompactCandidates_EmptyStore_ReturnsNoGroups()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("groups").GetArrayLength().ShouldBe(0);
        payload.GetProperty("candidateCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task CompactCandidates_GroupsStaleSimilarJournals_WithTheirContents()
    {
        await using var session = await McpTestSession.StartAsync();
        var stale = session.Clock.UtcNow.AddDays(-30);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var thirdId = Guid.NewGuid();
        var contents = new Dictionary<Guid, string>
        {
            [firstId] = "Tried Mediator, hit a wall with generic dispatch",
            [secondId] = "Mediator dispatch generics keep biting us",
            [thirdId] = "Generic dispatch issues with Mediator again today",
        };
        var similar = new float[][] { [1, 0.05f, 0], [1, 0, 0.05f], [1, 0.05f, 0.05f] };
        for (var i = 0; i < similar.Length; i++)
        {
            var id = new[] { firstId, secondId, thirdId }[i];
            await session.Store.UpsertAsync(Journal(id, contents[id], stale), similar[i], CancellationToken.None);
        }

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var payload = result.Payload();
        var groups = payload.GetProperty("groups");
        groups.GetArrayLength().ShouldBe(1);
        var group = groups[0];
        var ids = group.GetProperty("memoryIds").EnumerateArray().Select(value => value.GetGuid()).ToArray();
        ids.Length.ShouldBe(3);
        ids.ShouldContain(firstId);
        ids.ShouldContain(secondId);
        ids.ShouldContain(thirdId);
        group.GetProperty("similarity").GetDouble().ShouldBeGreaterThanOrEqualTo(0.85);
        var entries = group.GetProperty("entries");
        entries.GetArrayLength().ShouldBe(3);
        var entryContents = entries.EnumerateArray().Select(entry => entry.GetProperty("content").GetString()!)
            .OrderBy(value => value, StringComparer.Ordinal).ToArray();
        entryContents.ShouldBe(contents.Values.OrderBy(value => value, StringComparer.Ordinal).ToArray());
        payload.GetProperty("candidateCount").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task CompactCandidates_IgnoresFreshEntriesAndFacts()
    {
        await using var session = await McpTestSession.StartAsync();
        var stale = session.Clock.UtcNow.AddDays(-30);
        await session.Store.UpsertAsync(
            Journal(Guid.NewGuid(), "fresh journal note", session.Clock.UtcNow),
            new float[] { 1, 0, 0 },
            CancellationToken.None);
        await session.Store.UpsertAsync(
            Journal(Guid.NewGuid(), "stale standing fact", stale) with { Kind = MemoryKind.Fact },
            new float[] { 1, 0.05f, 0 },
            CancellationToken.None);

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>());

        result.Payload().GetProperty("groups").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task CompactCandidates_FailingPolicyRecords_SurfaceAsSupersedeCandidates()
    {
        await using var session = await McpTestSession.StartAsync();
        var failing = await SavePolicy(session, "retry the flaky deploy", confidence: 0.8);
        var healthy = await SavePolicy(session, "pin the LTS runtime", confidence: 0.9);
        await Outcomes(session, failing.Id, ("Worked", 1), ("Failed", 4));
        await Outcomes(session, healthy.Id, ("Worked", 3), ("Failed", 1));

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var policy = result.Payload().GetProperty("policy");
        policy.GetArrayLength().ShouldBe(1);
        var row = policy[0];
        row.GetProperty("id").GetGuid().ShouldBe(failing.Id);
        row.GetProperty("title").GetString().ShouldBe("retry the flaky deploy");
        row.GetProperty("workedCount").GetInt32().ShouldBe(1);
        row.GetProperty("failedCount").GetInt32().ShouldBe(4);
        row.GetProperty("confidence").GetDouble().ShouldBe(0.8);
    }

    [Fact]
    public async Task CompactCandidates_HealthyOrAbsentPolicy_KeepsThePayloadFreeOfTheSection()
    {
        await using var session = await McpTestSession.StartAsync();
        var stale = session.Clock.UtcNow.AddDays(-30);
        float[] firstCluster = [1f, 0.05f, 0];
        float[] secondCluster = [1f, 0.05f, 0.05f];
        await session.Store.UpsertAsync(
            Journal(Guid.NewGuid(), "cluster mate one", stale), firstCluster, CancellationToken.None);
        await session.Store.UpsertAsync(
            Journal(Guid.NewGuid(), "cluster mate two", stale), secondCluster, CancellationToken.None);
        var healthy = await SavePolicy(session, "healthy policy", confidence: 0.9);
        await Outcomes(session, healthy.Id, ("Worked", 3), ("Failed", 1));

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>());

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("groups").GetArrayLength().ShouldBe(1);
        result.Text().ShouldNotContain("policy");
    }

    private static async Task<KnowledgeRecord> SavePolicy(McpTestSession session, string title, double confidence)
    {
        return await session.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = McpTestSession.ClientActor,
            Title = title,
            Body = $"{title} - a policy record living in the knowledge store.",
            Tags = ["policy"],
            Confidence = confidence,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }

    private static async Task Outcomes(
        McpTestSession session,
        Guid recordId,
        params (string Verdict, int Times)[] verdicts)
    {
        foreach (var (verdict, times) in verdicts)
        {
            for (var index = 0; index < times; index++)
            {
                await session.Knowledge.AddOutcomeAsync(
                    new KnowledgeOutcomeInput { RecordId = recordId, Verdict = verdict, Actor = MemoryActor.Human },
                    CancellationToken.None);
            }
        }
    }

    private static MemoryRecord Journal(Guid id, string content, DateTimeOffset accessed)
    {
        return new MemoryRecord
        {
            Id = id,
            Content = content,
            Scope = MemoryScope.Project,
            Kind = MemoryKind.Journal,
            Actor = MemoryActor.Human,
            Tome = McpTestSession.ClientActor,
            ProjectId = "grimoire",
            CreatedAt = accessed,
            LastAccessedAt = accessed,
        };
    }


    [Fact]
    public async Task CompactCandidates_UnknownExplicitTome_CarriesTheNoneYetWarning()
    {
        await using var session = await McpTestSession.StartAsync();

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>
        {
            ["tome"] = "nonesuch-tome",
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("groups").GetArrayLength().ShouldBe(0);
        payload.GetProperty("warnings")[0].GetString()
            .ShouldBe("tome 'nonesuch-tome' is empty or does not exist. Known tome keys: (none yet)");
    }

    [Fact]
    public async Task CompactCandidates_KnownTomeWithoutDueCandidates_StaysSilent()
    {
        await using var session = await McpTestSession.StartAsync();
        var stale = session.Clock.UtcNow.AddDays(-30);
        float[] vector = [1f, 0f, 0f];
        await session.Store.UpsertAsync(
            Journal(Guid.NewGuid(), "Lone stale journal, no cluster mates", stale), vector, CancellationToken.None);

        var result = await session.Client.CallToolAsync("memory_compact_candidates", new Dictionary<string, object?>
        {
            ["tome"] = McpTestSession.ClientActor,
        });

        result.ShouldSucceed();
        var payload = result.Payload();
        payload.GetProperty("groups").GetArrayLength().ShouldBe(0);
        payload.TryGetProperty("warnings", out _).ShouldBeFalse();
    }
}
