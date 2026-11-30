using Grimoire.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace Grimoire.Core.Tests;

public sealed class KnowledgeFactImporterTests
{
    private const string DeployFact = "deploy on friday";

    private const string FreezeFact = "Deploys freeze at noon\nThe freeze is a hard gate.";

    private static readonly IReadOnlyDictionary<string, float[]> Vectors = new Dictionary<string, float[]>
    {
        [EmbedKey(DeployFact)] = [1f, 0f, 0f],
        [EmbedKey(FreezeFact)] = [0f, 1f, 0f],
    };

    private readonly FakeMemoryStore _store = new();

    private readonly FakeKnowledgeStore _knowledge = new(new FakeClock());

    private readonly FakeEmbeddingProvider _embeddings = new(Vectors);

    private readonly KnowledgeFactImporter _importer;

    public KnowledgeFactImporterTests()
    {
        var promotion = new KnowledgePromotionService(_store, _knowledge, _embeddings);
        _importer = new KnowledgeFactImporter(_store, promotion, _knowledge);
    }

    [Fact]
    public async Task Import_DryRun_ListsCandidatesAndWritesNothing()
    {
        var first = SeedFact(DeployFact, created: FakeClock.DefaultStart);
        var second = SeedFact(FreezeFact, importance: 0.8, created: FakeClock.DefaultStart.AddHours(1));

        var result = await _importer.ImportAsync(DryRun(), CancellationToken.None);

        result.Applied.ShouldBeFalse();
        result.Counts.Considered.ShouldBe(2);
        result.Counts.Imported.ShouldBe(0);
        result.Counts.Skipped.ShouldBe(0);
        result.Counts.Errors.ShouldBe(0);
        _knowledge.Saves.ShouldBeEmpty();
        result.Candidates.Select(candidate => candidate.MemoryId).ShouldBe([first.Id, second.Id]);

        var listed = result.Candidates.Single(candidate => candidate.MemoryId == second.Id);
        listed.Tome.ShouldBe("facts-tome");
        listed.Title.ShouldBe("Deploys freeze at noon");
        listed.BodyChars.ShouldBe(FreezeFact.Length);
        listed.Provenance.ShouldBe($"memory://{second.Id}");
    }

    [Fact]
    public async Task Import_DryRun_SkipsFactsAlreadyImported()
    {
        var imported = SeedFact(DeployFact);
        SeedFact(FreezeFact);
        await _knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = "facts-tome",
            Title = DeployFact,
            Body = DeployFact,
            Source = $"memory://{imported.Id}",
            Actor = TestMemories.Agent,
        }, CancellationToken.None);
        var savesBefore = _knowledge.Saves.Count;

        var result = await _importer.ImportAsync(DryRun(), CancellationToken.None);

        result.Counts.Considered.ShouldBe(2);
        result.Counts.Skipped.ShouldBe(1);
        result.Candidates.ShouldHaveSingleItem().MemoryId.ShouldNotBe(imported.Id);
        _knowledge.Saves.Count.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Import_AppliesWithProvenance()
    {
        var first = SeedFact(DeployFact);
        var second = SeedFact(FreezeFact, importance: 0.8);

        var result = await _importer.ImportAsync(Apply(), CancellationToken.None);

        result.Applied.ShouldBeTrue();
        result.Counts.Considered.ShouldBe(2);
        result.Counts.Imported.ShouldBe(2);
        result.Counts.Skipped.ShouldBe(0);
        result.Counts.Errors.ShouldBe(0);
        _knowledge.Saves.Count.ShouldBe(2);
        _knowledge.Saves.ShouldContain(saved => saved.Source == $"memory://{first.Id}" && saved.Domain == "facts-tome");
        var freeze = _knowledge.Saves.Single(saved => saved.Source == $"memory://{second.Id}");
        freeze.Title.ShouldBe("Deploys freeze at noon");
        freeze.Body.ShouldBe(FreezeFact);
        freeze.Confidence.ShouldBe(0.8);
        freeze.Actor.ShouldBe(TestMemories.Agent);
    }

    [Fact]
    public async Task Import_AppliedTwice_IsIdempotent()
    {
        SeedFact(DeployFact);
        SeedFact(FreezeFact);

        var firstRun = await _importer.ImportAsync(Apply(), CancellationToken.None);
        var secondRun = await _importer.ImportAsync(Apply(), CancellationToken.None);

        firstRun.Counts.Imported.ShouldBe(2);
        secondRun.Counts.Considered.ShouldBe(2);
        secondRun.Counts.Imported.ShouldBe(0);
        secondRun.Counts.Skipped.ShouldBe(2);
        secondRun.Counts.Errors.ShouldBe(0);
        _knowledge.Saves.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Import_ExcludesTombstonedAndSupersededFacts()
    {
        SeedFact(DeployFact);
        SeedFact("tombstoned fact", status: MemoryStatus.Tombstoned, tombstoneReason: "wrong");
        SeedFact("superseded fact", status: MemoryStatus.Superseded);

        var result = await _importer.ImportAsync(DryRun(), CancellationToken.None);

        result.Counts.Considered.ShouldBe(1);
        result.Candidates.ShouldHaveSingleItem().Title.ShouldBe(DeployFact);
    }

    [Fact]
    public async Task Import_ExcludesPersonaFacts()
    {
        SeedFact(DeployFact);
        SeedFact("persona identity text", tags: ["persona", "persona:identity"]);

        var result = await _importer.ImportAsync(DryRun(), CancellationToken.None);

        result.Counts.Considered.ShouldBe(1);
    }

    [Fact]
    public async Task Import_CountsErrorsAndCarriesOn()
    {
        SeedFact(DeployFact);
        SeedFact(FreezeFact);
        _knowledge.SaveFailure = new InvalidOperationException("knowledge write refused");

        var result = await _importer.ImportAsync(Apply(), CancellationToken.None);

        result.Counts.Considered.ShouldBe(2);
        result.Counts.Imported.ShouldBe(0);
        result.Counts.Errors.ShouldBe(2);
        result.Failures.ShouldAllBe(failure => failure.Message.Contains("knowledge write refused"));
    }

    [Fact]
    public async Task Import_FiltersByTome()
    {
        SeedFact(DeployFact, tome: "facts-tome");
        SeedFact("coffee brewing notes", tome: "other-tome");

        var result = await _importer.ImportAsync(DryRun() with { Tome = "facts-tome" }, CancellationToken.None);

        result.Counts.Considered.ShouldBe(1);
        result.Candidates.ShouldHaveSingleItem().Tome.ShouldBe("facts-tome");
    }

    private static string EmbedKey(string content)
    {
        var title = content.Split('\n').First(line => !string.IsNullOrWhiteSpace(line)).Trim();
        return $"{title}\n{content}";
    }

    private MemoryRecord SeedFact(
        string content,
        string tome = "facts-tome",
        double importance = 0.5,
        MemoryStatus status = MemoryStatus.Active,
        string? tombstoneReason = null,
        IReadOnlyList<string>? tags = null,
        DateTimeOffset? created = null)
    {
        var vector = Vectors.TryGetValue(EmbedKey(content), out var registered) ? registered : [0f, 1f, 0f];
        var record = TestMemories.Create(
            content,
            vector,
            kind: MemoryKind.Fact,
            created: created,
            importance: importance,
            status: status,
            tombstoneReason: tombstoneReason,
            tags: tags,
            tome: tome);
        _store.Seed(record, vector);
        return record;
    }

    private static KnowledgeImportRequest DryRun() => new() { Actor = TestMemories.Agent };

    private static KnowledgeImportRequest Apply() => new() { Actor = TestMemories.Agent, Apply = true };
}
