using Grimoire.Cli.Tests.Fakes;
using Grimoire.Core;
using Shouldly;
using Xunit;

namespace Grimoire.Cli.Tests;

public sealed class ReflectionCommandTests : IDisposable
{
    private static readonly string Tome = "my-tome";

    private readonly TestHost _host = new();

    [Fact]
    public async Task Candidates_ListsJournalClustersAndSupersedeCandidates()
    {
        var first = SeedStaleJournal("deploy trainwreck one", [1f, 0.05f, 0]);
        var second = SeedStaleJournal("deploy trainwreck two", [1f, 0, 0.05f]);
        var failing = await SavePolicy("retry the flaky deploy");
        var healthy = await SavePolicy("pin the LTS runtime");
        await Outcomes(failing.Id, ("Worked", 1), ("Failed", 4));
        await Outcomes(healthy.Id, ("Worked", 3), ("Failed", 1));

        var code = await _host.RunAsync("reflection", "candidates", "--tome", Tome);

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("journal clusters");
        output.ShouldContain(first.Id.ToString());
        output.ShouldContain(second.Id.ToString());
        output.ShouldContain("policy supersede candidates");
        output.ShouldContain(failing.Title);
        output.ShouldNotContain(healthy.Title);
        _host.Knowledge.PolicyQueries.ShouldHaveSingleItem().ShouldBe(Tome);
    }

    [Fact]
    public async Task Candidates_EmptyTome_PrintsBothNotices()
    {
        var code = await _host.RunAsync("reflection", "candidates", "--tome", Tome);

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain($"No stale journal clusters in tome '{Tome}'.");
        output.ShouldContain($"No supersede candidates in tome '{Tome}'.");
    }

    [Fact]
    public async Task Candidates_WithoutTheTomeFlag_FallsBackToTheDefaultTome()
    {
        var code = await _host.RunAsync("reflection", "candidates");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Knowledge.PolicyQueries.ShouldHaveSingleItem().ShouldBe(TomeKey.DefaultTome);
        _host.Output.ToString().ShouldContain($"tome '{TomeKey.DefaultTome}'");
    }

    [Fact]
    public async Task UnknownAction_IsUsage()
    {
        var code = await _host.RunAsync("reflection", "supersede");

        code.ShouldBe(ExitCodes.Usage);
    }

    [Fact]
    public async Task Help_RendersTheReflectionVerb()
    {
        var code = await _host.RunAsync("help", "reflection");

        code.ShouldBe(ExitCodes.Ok);
        var output = _host.Output.ToString();
        output.ShouldContain("Usage: grimoire reflection candidates");
        output.ShouldContain("--tome");
    }

    private MemoryRecord SeedStaleJournal(string content, float[] vector)
    {
        var record = new MemoryRecord
        {
            Id = Guid.NewGuid(),
            Content = content,
            Scope = MemoryScope.Project,
            Kind = MemoryKind.Journal,
            Actor = MemoryActor.Human,
            Tome = Tome,
            CreatedAt = _host.Clock.UtcNow.AddDays(-30),
            LastAccessedAt = _host.Clock.UtcNow.AddDays(-30),
        };
        _host.Store.Seed(record, vector);
        return record;
    }

    private async Task<KnowledgeRecord> SavePolicy(string title)
    {
        return await _host.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = Tome,
            Title = title,
            Body = $"{title} - a policy fact that keeps getting applied.",
            Tags = ["policy"],
            Confidence = 0.8,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }

    private async Task Outcomes(Guid recordId, params (string Verdict, int Times)[] verdicts)
    {
        foreach (var (verdict, times) in verdicts)
        {
            for (var index = 0; index < times; index++)
            {
                await _host.Knowledge.AddOutcomeAsync(
                    new KnowledgeOutcomeInput { RecordId = recordId, Verdict = verdict, Actor = MemoryActor.Human },
                    CancellationToken.None);
            }
        }
    }

    public void Dispose() => _host.Dispose();
}
