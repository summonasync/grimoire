using Grimoire.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace Grimoire.Core.Tests;

public sealed class KnowledgePromotionServiceTests
{
    private const string CandidateEmbed = "deploy window moved\nThe staging deploy window moved to friday.";

    private static readonly IReadOnlyDictionary<string, float[]> Vectors = new Dictionary<string, float[]>
    {
        [CandidateEmbed] = [1f, 0f, 0f],
        ["staging deploy window moved to friday."] = [0.9f, 0.43589f, 0f],
        ["halfway related note"] = [0.5f, 0.866f, 0f],
        ["coffee brewing notes"] = [0f, 1f, 0f],
    };

    private readonly FakeMemoryStore _store = new();

    private readonly FakeKnowledgeStore _knowledge = new(new FakeClock());

    private readonly FakeEmbeddingProvider _embeddings = new(Vectors);

    private readonly FakeClock _clock = new();

    private readonly KnowledgePromotionService _service;

    public KnowledgePromotionServiceTests()
    {
        _service = new KnowledgePromotionService(_store, _knowledge, _embeddings);
    }

    [Fact]
    public async Task Promote_StampsMemoryProvenanceOnTheKnowledgeRecord()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.Record.Source.ShouldBe($"memory://{source.Id}");
        result.Record.Domain.ShouldBe("probe-tome");
        result.Record.Title.ShouldBe("deploy window moved");
        result.Record.Body.ShouldBe("The staging deploy window moved to friday.");
        result.Record.Tags.ShouldBe(["ops"]);
        result.Record.Confidence.ShouldBe(0.7);
        result.Record.Actor.ShouldBe(TestMemories.Agent);
        _knowledge.Saves.ShouldHaveSingleItem().Source.ShouldBe($"memory://{source.Id}");
    }

    [Fact]
    public async Task Promote_NearDuplicateInTheTome_WarnsWithoutBlocking()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        var near = SeedMemory("staging deploy window moved to friday.", [0.9f, 0.43589f, 0f]);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        var match = result.NearMatches.Single();
        match.MemoryId.ShouldBe(near.Id);
        match.Similarity.ShouldBe(0.9, 0.001);
        match.Snippet.ShouldBe("staging deploy window moved to friday.");
        _knowledge.Saves.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Promote_ExcludesTheSourceMemoryFromNearMatches()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [1f, 0f, 0f], kind: MemoryKind.Fact);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_BelowTheThreshold_CarriesNoNearMatches()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory("halfway related note", [0.5f, 0.866f, 0f]);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_AppliesTheConfiguredThreshold()
    {
        var service = new KnowledgePromotionService(_store, _knowledge, _embeddings, new MemoryEngineOptions { NearDuplicateSimilarityThreshold = 0.95 });
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory("staging deploy window moved to friday.", [0.9f, 0.43589f, 0f]);

        var result = await service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_MissingSourceMemory_ThrowsNamingTheId()
    {
        var ghost = Guid.NewGuid();

        var error = await Should.ThrowAsync<KnowledgeSourceMemoryNotFoundException>(() =>
            _service.PromoteAsync(Request(ghost), CancellationToken.None));

        error.Message.ShouldContain(ghost.ToString());
        _knowledge.Saves.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_LeavesTheSourceMemoryUntouched()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);

        await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        _store.UpdateCount.ShouldBe(0);
        _store.DeleteCount.ShouldBe(0);
        _store.UpsertCount.ShouldBe(0);
        var after = await _store.GetAsync(source.Id, CancellationToken.None);
        after.ShouldNotBeNull();
        after.Status.ShouldBe(MemoryStatus.Active);
        after.TombstoneReason.ShouldBeNull();
    }

    [Fact]
    public async Task Promote_ProbesOnlyTheTargetTome()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory("staging deploy window moved to friday.", [0.9f, 0.43589f, 0f], tome: "other-tome");

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_SkipsPersonaRecordsInTheProbe()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory("staging deploy window moved to friday.", [0.9f, 0.43589f, 0f], tags: ["persona", "persona:identity"]);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Promote_CapsNearMatchesAtThree()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedNear(0.9f);
        SeedNear(0.89f);
        SeedNear(0.88f);
        SeedNear(0.87f);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.Count.ShouldBe(3);
        result.NearMatches[0].Similarity.ShouldBe(0.9, 0.001);
        result.NearMatches[1].Similarity.ShouldBe(0.89, 0.001);
        result.NearMatches[2].Similarity.ShouldBe(0.88, 0.001);
    }

    [Fact]
    public async Task Promote_TruncatesTheSnippetToOneSixtyChars()
    {
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory(new string('x', 200) + "\nsecond line", [0.9f, 0.43589f, 0f]);

        var result = await _service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.Single().Snippet.ShouldBe(new string('x', 160));
    }

    [Fact]
    public async Task Promote_EngineOptionsOwnTheProbeCapAndSnippetSizes()
    {
        var service = new KnowledgePromotionService(_store, _knowledge, _embeddings, new MemoryEngineOptions
        {
            KnowledgeProbeLimit = 2,
            KnowledgeNearMatchCap = 3,
            KnowledgeNearSnippetChars = 10,
        });
        var source = SeedMemory("staging deploy window moved to friday.", [0f, 1f, 0f], kind: MemoryKind.Fact);
        SeedMemory(new string('y', 30) + "\nsecond line", [0.9f, 0.43589f, 0f]);
        SeedNear(0.88f);
        SeedNear(0.86f);

        var result = await service.PromoteAsync(Request(source.Id), CancellationToken.None);

        result.NearMatches.Select(match => match.Similarity).ShouldBe([0.9, 0.88], tolerance: 0.001);
        result.NearMatches[0].Snippet.Length.ShouldBe(10);
    }

    private MemoryRecord SeedMemory(
        string content,
        float[] vector,
        MemoryKind kind = MemoryKind.Journal,
        string tome = "probe-tome",
        IReadOnlyList<string>? tags = null)
    {
        var record = TestMemories.Create(content, vector, kind: kind, tome: tome, tags: tags);
        _store.Seed(record, vector);
        return record;
    }

    private void SeedNear(float similarity)
    {
        var vector = new[] { similarity, (float)Math.Sqrt(1 - similarity * similarity), 0f };
        SeedMemory($"near {similarity}", vector);
    }

    private static KnowledgePromotionRequest Request(Guid sourceId) => new()
    {
        SourceMemoryId = sourceId,
        Domain = "probe-tome",
        Title = "deploy window moved",
        Body = "The staging deploy window moved to friday.",
        Tags = ["ops"],
        Confidence = 0.7,
        Actor = TestMemories.Agent,
    };
}
