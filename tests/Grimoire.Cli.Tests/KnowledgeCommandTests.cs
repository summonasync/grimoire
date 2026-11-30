using System.Text.Json;
using Grimoire.Cli.Tests.Fakes;
using Grimoire.Core;
using Shouldly;
using Xunit;

namespace Grimoire.Cli.Tests;

public sealed class KnowledgeCommandTests : IDisposable
{
    private const string FactBody = "The staging deploy window moved to friday.";

    private static readonly string FactContent = $"deploy window moved\n{FactBody}";

    private static readonly string PromotionEmbed = $"deploy window moved\n{FactContent}";

    private readonly TestHost _host = new(
        embeddings: new StubEmbeddings(new Dictionary<string, float[]>
        {
            [PromotionEmbed] = [1f, 0f],
            ["coffee brewing notes"] = [0f, 1f, 0f],
        }));

    [Fact]
    public async Task List_FlowsFiltersIntoTheStoreQuery()
    {
        var code = await _host.RunAsync(
            "knowledge", "list", "--tome", "Dev", "--tag", "a,b", "--actor", "gorefiend",
            "--since", "2026-11-01", "--until", "2026-12-01", "--limit", "5");

        code.ShouldBe(ExitCodes.Ok);
        var query = _host.Knowledge.EnumeratedQueries.ShouldHaveSingleItem();
        query.Domain.ShouldBe("dev");
        query.Tags.ShouldBe(["a", "b"]);
        query.Actor.ShouldBe("gorefiend");
        query.CreatedAfter.ShouldNotBeNull();
        query.CreatedBefore.ShouldNotBeNull();
        query.Limit.ShouldBe(5);
    }

    [Fact]
    public async Task List_EmptyStore_PrintsNotice()
    {
        var code = await _host.RunAsync("knowledge", "list");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("No knowledge records.");
    }

    [Fact]
    public async Task List_RendersTheTableWithSavedRecords()
    {
        await Save("first fact", "dev");
        await Save("second fact", "dev");

        var code = await _host.RunAsync("knowledge", "list", "--tome", "dev");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("id");
        output.ShouldContain("first fact");
        output.ShouldContain("second fact");
    }

    [Fact]
    public async Task Upsert_CreatesWithTomeActorAndTags()
    {
        var code = await _host.RunAsync(
            "knowledge", "upsert", "the deploy window moved", "--title", "deploy window",
            "--tome", "Dev", "--tags", "ops,api", "--confidence", "0.9");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var input = _host.Knowledge.Saves.ShouldHaveSingleItem();
        input.Domain.ShouldBe("dev");
        input.Title.ShouldBe("deploy window");
        input.Tags.ShouldBe(["ops", "api"]);
        input.Confidence.ShouldBe(0.9);
        input.Actor.ShouldBe(MemoryActor.Human);
        _host.Output.ToString().ShouldContain("Upserted");
    }

    [Fact]
    public async Task Upsert_RewriteBumpsVersionAndHistoryStaysReadable()
    {
        var created = await Save("first draft", "dev");

        var rewrite = await _host.RunAsync(
            "knowledge", "upsert", "second draft", "--title", "first draft",
            "--tome", "dev", "--id", created.Id.ToString());

        rewrite.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Output.ToString().ShouldContain("v2");

        var drillIn = await _host.RunAsync("knowledge", "get", created.Id.ToString());
        drillIn.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("v2, confidence");
        output.ShouldContain("second draft");
        output.ShouldContain("v1");
        output.ShouldContain("first draft");
    }

    [Fact]
    public async Task Upsert_MissingTitle_IsUsage()
    {
        var code = await _host.RunAsync("knowledge", "upsert", "body only");

        code.ShouldBe(ExitCodes.Usage);
    }

    [Fact]
    public async Task Get_UnknownId_ExitsNotFound()
    {
        var code = await _host.RunAsync("knowledge", "get", Guid.NewGuid().ToString());

        code.ShouldBe(ExitCodes.NotFound);
    }

    [Fact]
    public async Task Get_OutcomedRecord_PrintsTheAggregateLine()
    {
        var counted = await Save("aggregated fact", "dev");
        await _host.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = counted.Id, Verdict = "Worked", Actor = MemoryActor.Human }, CancellationToken.None);
        await _host.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = counted.Id, Verdict = "Failed", Actor = MemoryActor.Human }, CancellationToken.None);

        var code = await _host.RunAsync("knowledge", "get", counted.Id.ToString());

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("worked: 1 failed: 1 last:");
        output.ShouldContain("Worked");
        output.ShouldContain("Failed");
    }

    [Fact]
    public async Task Get_NeverOutcomedRecord_SkipsTheAggregateLine()
    {
        var untouched = await Save("quiet fact", "dev");

        var code = await _host.RunAsync("knowledge", "get", untouched.Id.ToString());

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldNotContain("worked:");
        output.ShouldContain("outcomes:");
        output.ShouldContain("(none)");
    }

    [Fact]
    public async Task Top_PrintsRankedTableForTheTome()
    {
        await Save("low confidence", "dev", confidence: 0.2);
        await Save("high confidence", "dev", confidence: 0.9);
        await Save("other tome", "ops");

        var code = await _host.RunAsync("knowledge", "top", "dev", "--limit", "1");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("high confidence");
        output.ShouldNotContain("low confidence");
        output.ShouldNotContain("other tome");
    }

    [Fact]
    public async Task Top_TableCarriesTheOutcomeColumns()
    {
        var counted = await Save("counted fact", "dev", confidence: 0.9);
        await Save("plain fact", "dev", confidence: 0.4);
        await _host.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = counted.Id, Verdict = "Worked", Actor = MemoryActor.Human }, CancellationToken.None);
        await _host.Knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = counted.Id, Verdict = "Failed", Actor = MemoryActor.Human }, CancellationToken.None);

        var code = await _host.RunAsync("knowledge", "top", "dev");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var table = _host.Output.ToString().Split('\n');
        var header = Cells(table[0]);
        var okColumn = Array.IndexOf(header, "ok");
        var failColumn = Array.IndexOf(header, "fail");
        okColumn.ShouldBeGreaterThan(0);
        failColumn.ShouldBeGreaterThan(okColumn);
        var countedRow = Cells(table.Single(line => line.Contains("counted fact")));
        countedRow[okColumn].ShouldBe("1");
        countedRow[failColumn].ShouldBe("1");
        var plainRow = Cells(table.Single(line => line.Contains("plain fact")));
        plainRow[okColumn].ShouldBe("0");
        plainRow[failColumn].ShouldBe("0");
    }

    [Fact]
    public async Task Search_EmptyResult_PrintsNotice()
    {
        var code = await _host.RunAsync("knowledge", "search", "anything");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("No knowledge matches 'anything'.");
    }

    [Fact]
    public async Task Promote_DerivesTitleStampsProvenanceAndKeepsTheMemoryActive()
    {
        var source = SeedMemory(FactContent, "probe-tome", [1f, 0f]);

        var code = await _host.RunAsync("knowledge", "promote", source.Id.ToString(), "--tome", "ops");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var input = _host.Knowledge.Saves.ShouldHaveSingleItem();
        input.Domain.ShouldBe("ops");
        input.Title.ShouldBe("deploy window moved");
        input.Body.ShouldBe(FactContent);
        input.Source.ShouldBe($"memory://{source.Id}");
        input.Actor.ShouldBe(MemoryActor.Human);
        _host.Output.ToString().ShouldContain("the memory stays Active");
    }

    [Fact]
    public async Task Promote_NearDuplicateMemory_WarnsWithoutBlocking()
    {
        var source = SeedMemory(FactContent, "probe-tome", [1f, 0f]);
        SeedMemory(FactContent, "probe-tome", [0.9f, 0.43589f]);

        var code = await _host.RunAsync("knowledge", "promote", source.Id.ToString());

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("Warning:");
        output.ShouldContain("similarity 0.900");
    }

    [Fact]
    public async Task Promote_MissingMemory_ExitsNotFound()
    {
        var code = await _host.RunAsync("knowledge", "promote", Guid.NewGuid().ToString());

        code.ShouldBe(ExitCodes.NotFound);
    }

    [Fact]
    public async Task Link_JoinsTwoRecordsAndRejectsDangling()
    {
        var first = await Save("first", "dev");
        var second = await Save("second", "dev");

        var linked = await _host.RunAsync("knowledge", "link", first.Id.ToString(), second.Id.ToString(), "relates-to");

        linked.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Output.ToString().ShouldContain("[relates-to]");

        var dangling = await _host.RunAsync("knowledge", "link", first.Id.ToString(), Guid.NewGuid().ToString(), "relates-to");

        dangling.ShouldBe(ExitCodes.NotFound);
    }

    [Fact]
    public async Task Export_WritesValidJsonlRowsToFile()
    {
        var created = await Save("exported fact", "dev", tags: ["ops"], source: "memory://" + Guid.NewGuid());

        var path = Path.Combine(Path.GetTempPath(), "grimoire-cli-tests", Guid.NewGuid().ToString("N"), "knowledge.jsonl");
        var code = await _host.RunAsync("knowledge", "export", "--out", path, "--tome", "dev");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var lines = File.ReadAllLines(path);
        lines.Length.ShouldBe(1);
        var row = JsonDocument.Parse(lines[0]).RootElement;
        row.GetProperty("id").GetString().ShouldBe(created.Id.ToString());
        row.GetProperty("domain").GetString().ShouldBe("dev");
        row.GetProperty("title").GetString().ShouldBe("exported fact");
        row.GetProperty("tags").EnumerateArray().ShouldHaveSingleItem();
        row.GetProperty("actor").GetProperty("alias").GetString().ShouldBe("human");
        row.GetProperty("version").GetInt32().ShouldBe(1);
        _host.Output.ToString().ShouldContain($"Exported 1 knowledge records to '{path}'");
    }

    [Fact]
    public async Task Export_ToStdout_StreamsRowsOnly()
    {
        await Save("streamed fact", "dev");

        var code = await _host.RunAsync("knowledge", "export");

        code.ShouldBe(ExitCodes.Ok);
        var lines = _host.Output
            .ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.StartsWith('{'))
            .ToList();
        lines.ShouldHaveSingleItem();
        JsonDocument.Parse(lines[0]).RootElement.GetProperty("title").GetString().ShouldBe("streamed fact");
    }

    [Fact]
    public async Task ImportFacts_DryRunListsCandidatesWithoutWriting()
    {
        SeedMemory(FactContent, "probe-tome", [1f, 0f], kind: MemoryKind.Fact);

        var code = await _host.RunAsync("knowledge", "import-facts", "--tome", "probe-tome");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        var output = _host.Output.ToString();
        output.ShouldContain("would import");
        output.ShouldContain("Dry run only; rerun with --apply");
        output.ShouldContain("1 facts considered: 0 imported");
        _host.Knowledge.Saves.ShouldBeEmpty();
    }

    [Fact]
    public async Task ImportFacts_AppliesIdempotently()
    {
        SeedMemory(FactContent, "probe-tome", [1f, 0f], kind: MemoryKind.Fact);

        var applied = await _host.RunAsync("knowledge", "import-facts", "--tome", "probe-tome", "--apply");
        var rerun = await _host.RunAsync("knowledge", "import-facts", "--tome", "probe-tome", "--apply");

        applied.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        rerun.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Knowledge.Saves.ShouldHaveSingleItem().Source.ShouldStartWith("memory://");
        _host.Output.ToString().ShouldContain("1 facts considered: 0 imported, 1 skipped");
    }

    [Fact]
    public async Task Help_RendersTheKnowledgeVerbsWithoutGlue()
    {
        var code = await _host.RunAsync("help", "knowledge");

        code.ShouldBe(ExitCodes.Ok);
        var output = _host.Output.ToString();
        output.ShouldContain("Usage: grimoire knowledge <list | get <id> | top <tome> | search <query> | upsert <body>");
        foreach (var flag in new[] { "--tome", "--tag", "--actor", "--title", "--confidence", "--apply", "--out" })
        {
            output.ShouldContain(flag);
        }
    }

    [Fact]
    public async Task UnknownAction_IsUsage()
    {
        var code = await _host.RunAsync("knowledge", "purge");

        code.ShouldBe(ExitCodes.Usage);
    }

    private static string[] Cells(string line) =>
        System.Text.RegularExpressions.Regex.Split(line.TrimEnd('\r'), @"\s{2,}");

    private async Task<KnowledgeRecord> Save(
        string title,
        string tome,
        double confidence = 0.5,
        IReadOnlyList<string>? tags = null,
        string? source = null)
    {
        return await _host.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = tome,
            Title = title,
            Body = $"{title} body",
            Tags = tags ?? [],
            Source = source,
            Confidence = confidence,
            Actor = MemoryActor.Human,
        }, CancellationToken.None);
    }

    private MemoryRecord SeedMemory(string content, string tome, float[] vector, MemoryKind kind = MemoryKind.Journal)
    {
        var record = new MemoryRecord
        {
            Id = Guid.NewGuid(),
            Content = content,
            Scope = MemoryScope.Project,
            Kind = kind,
            Actor = MemoryActor.Human,
            Tome = tome,
            CreatedAt = _host.Clock.UtcNow,
            LastAccessedAt = _host.Clock.UtcNow,
        };
        _host.Store.Seed(record, vector);
        return record;
    }

    public void Dispose() => _host.Dispose();
}
