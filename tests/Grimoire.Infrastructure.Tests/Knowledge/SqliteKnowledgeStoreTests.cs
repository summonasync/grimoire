using Grimoire.Core;
using Grimoire.Infrastructure.Knowledge;
using Grimoire.Infrastructure.Tests.Fakes;
using Microsoft.Data.Sqlite;
using Shouldly;
using Xunit;

namespace Grimoire.Infrastructure.Tests.Knowledge;

public sealed class SqliteKnowledgeStoreTests : IDisposable
{
    private static readonly MemoryActor Actor = MemoryActor.Agent("gorefiend", "claude");

    private static readonly MemoryActor HumanActor = MemoryActor.Human;

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "grimoire-knowledge-tests", Guid.NewGuid().ToString("N"));

    private readonly FakeClock _clock = new();

    private readonly SqliteKnowledgeStore _store;

    private readonly string _databasePath;

    public SqliteKnowledgeStoreTests()
    {
        Directory.CreateDirectory(_directory);
        _databasePath = Path.Combine(_directory, "knowledge.db");
        _store = new SqliteKnowledgeStore(_databasePath, _clock);
    }

    [Fact]
    public async Task Save_NewRecord_RoundTripsWithProvenance()
    {
        var saved = await _store.SaveAsync(Input("Dependency pin", "Microsoft.Data.Sqlite stays on the 10.x LTS line."), CancellationToken.None);

        var read = await _store.GetAsync(saved.Id, CancellationToken.None);

        read.ShouldNotBeNull();
        read.Id.ShouldBe(saved.Id);
        read.Domain.ShouldBe("dev");
        read.Title.ShouldBe("Dependency pin");
        read.Body.ShouldBe("Microsoft.Data.Sqlite stays on the 10.x LTS line.");
        read.Tags.ShouldBe(["pins"]);
        read.Source.ShouldBeNull();
        read.Actor.Alias.ShouldBe("gorefiend");
        read.Actor.Vendor.ShouldBe("claude");
        read.Version.ShouldBe(1);
        read.CreatedAt.ShouldBe(FakeClock.DefaultStart);
        read.UpdatedAt.ShouldBe(FakeClock.DefaultStart);
    }

    [Fact]
    public async Task Save_WithSourceAndHumanActor_KeepsBoth()
    {
        var input = Input("Owner ruling", "Grimoire wins on conflict.", source: "memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70") with { Actor = HumanActor };
        var saved = await _store.SaveAsync(input, CancellationToken.None);

        var read = await _store.GetAsync(saved.Id, CancellationToken.None);

        read.ShouldNotBeNull();
        read.Source.ShouldBe("memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70");
        read.Actor.ShouldBe(HumanActor);
    }

    [Fact]
    public async Task FindBySource_ReturnsTheRecordCarryingThatProvenance()
    {
        const string provenance = "memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70";
        await _store.SaveAsync(Input("Unrelated", "no provenance here"), CancellationToken.None);
        var promoted = await _store.SaveAsync(Input("Owner ruling", "Grimoire wins on conflict.", source: provenance), CancellationToken.None);

        var found = await _store.FindBySourceAsync(provenance, CancellationToken.None);

        found.ShouldNotBeNull();
        found.Id.ShouldBe(promoted.Id);
    }

    [Fact]
    public async Task FindBySource_UnknownSource_ReturnsNull()
    {
        await _store.SaveAsync(Input("Unrelated", "no provenance here"), CancellationToken.None);

        var found = await _store.FindBySourceAsync("memory://0198e5e6-1a2b-4c3d-8e9f-2b3c4d5e6f70", CancellationToken.None);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task FindBySource_BlankSource_Throws()
    {
        await Should.ThrowAsync<ArgumentException>(() =>
            _store.FindBySourceAsync(" ", CancellationToken.None));
    }

    [Fact]
    public async Task Save_Rewrite_WritesVersionRowAndKeepsOldVersionReadable()
    {
        _clock.MoveTo(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var original = await _store.SaveAsync(Input("Loopback rule", "The HTTP face binds 127.0.0.1 only."), CancellationToken.None);

        _clock.Advance(TimeSpan.FromHours(3));
        var rewritten = await _store.SaveAsync(Input("Loopback rule", "Loopback is the security boundary; never bind public.", source: "adr-011")
            with
        {
            Id = original.Id,
            Actor = HumanActor,
        }, CancellationToken.None);

        var read = await _store.GetAsync(original.Id, CancellationToken.None);
        read.ShouldNotBeNull();
        read.Title.ShouldBe("Loopback rule");
        read.Body.ShouldBe("Loopback is the security boundary; never bind public.");
        read.Source.ShouldBe("adr-011");
        read.Actor.ShouldBe(HumanActor);
        read.Version.ShouldBe(2);
        read.UpdatedAt.ShouldBe(new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero));

        var versions = await _store.GetVersionsAsync(original.Id, CancellationToken.None);
        versions.Count.ShouldBe(1);
        var old = versions[0];
        old.RecordId.ShouldBe(original.Id);
        old.Version.ShouldBe(1);
        old.Title.ShouldBe("Loopback rule");
        old.Body.ShouldBe("The HTTP face binds 127.0.0.1 only.");
        old.Actor.ShouldBe(Actor);
        old.SavedAt.ShouldBe(new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Save_RewriteOfMissingId_Throws()
    {
        var missing = Guid.NewGuid();

        var rejection = await Should.ThrowAsync<KnowledgeRecordNotFoundException>(() =>
            _store.SaveAsync(Input("Whatever", "body") with { Id = missing }, CancellationToken.None));

        rejection.Message.ShouldContain(missing.ToString());
    }

    [Fact]
    public async Task Link_ReadsBackFromBothEndpoints()
    {
        var from = await _store.SaveAsync(Input("WAL mode", "WAL keeps concurrent writers safe in-process."), CancellationToken.None);
        var to = await _store.SaveAsync(Input("FTS5", "Search runs over title and body."), CancellationToken.None);

        var linked = await _store.LinkAsync(new KnowledgeEdgeInput { FromId = from.Id, ToId = to.Id, Relation = "supports", Actor = Actor }, CancellationToken.None);

        linked.Id.ShouldNotBe(Guid.Empty);
        linked.CreatedAt.ShouldBe(FakeClock.DefaultStart);
        (await _store.GetEdgesAsync(from.Id, CancellationToken.None)).ShouldHaveSingleItem()
            .ShouldSatisfyAllConditions(
                edge => edge.FromId.ShouldBe(from.Id),
                edge => edge.ToId.ShouldBe(to.Id),
                edge => edge.Relation.ShouldBe("supports"),
                edge => edge.Actor.ShouldBe(Actor));
        (await _store.GetEdgesAsync(to.Id, CancellationToken.None)).ShouldHaveSingleItem()
            .FromId.ShouldBe(from.Id);
    }

    [Theory]
    [InlineData(EdgeSide.From)]
    [InlineData(EdgeSide.To)]
    public async Task Link_DanglingEndpoint_IsRejected(EdgeSide side)
    {
        var anchor = await _store.SaveAsync(Input("Anchor", "A real record."), CancellationToken.None);
        var ghost = Guid.NewGuid();
        var edge = side == EdgeSide.From
            ? new KnowledgeEdgeInput { FromId = ghost, ToId = anchor.Id, Relation = "supports", Actor = Actor }
            : new KnowledgeEdgeInput { FromId = anchor.Id, ToId = ghost, Relation = "supports", Actor = Actor };

        var rejection = await Should.ThrowAsync<KnowledgeDanglingReferenceException>(() =>
            _store.LinkAsync(edge, CancellationToken.None));

        rejection.Message.ShouldContain(ghost.ToString());
    }

    [Fact]
    public async Task AddOutcome_ReadsBackNewestFirst()
    {
        var record = await _store.SaveAsync(Input("Unicode61", "The tokenizer folds case for search."), CancellationToken.None);

        var first = await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "worked", Note = "found the config key", Actor = Actor }, CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(30));
        var second = await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "regression", Actor = HumanActor }, CancellationToken.None);

        var outcomes = await _store.GetOutcomesAsync(record.Id, CancellationToken.None);
        outcomes.Select(outcome => outcome.Id).ShouldBe([second.Id, first.Id]);
        outcomes[0].Verdict.ShouldBe("regression");
        outcomes[0].Note.ShouldBeNull();
        outcomes[0].Actor.ShouldBe(HumanActor);
        outcomes[1].Note.ShouldBe("found the config key");
        outcomes[1].CreatedAt.ShouldBe(FakeClock.DefaultStart);
    }

    [Fact]
    public async Task AddOutcome_MissingRecord_IsRejected()
    {
        var ghost = Guid.NewGuid();

        var rejection = await Should.ThrowAsync<KnowledgeRecordNotFoundException>(() =>
            _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = ghost, Verdict = "worked", Actor = Actor }, CancellationToken.None));

        rejection.Message.ShouldContain(ghost.ToString());
    }

    [Fact]
    public async Task AddOutcome_IncrementsWorkedAndFailedCountsOnTheRecord()
    {
        var record = await _store.SaveAsync(Input("Counted record", "verdicts land as denormalized counts."), CancellationToken.None);

        await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "Worked", Actor = Actor }, CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(10));
        await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "worked", Actor = Actor }, CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(10));
        await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "Failed", Actor = Actor }, CancellationToken.None);

        var read = await _store.GetAsync(record.Id, CancellationToken.None);
        read.ShouldNotBeNull();
        read.WorkedCount.ShouldBe(2);
        read.FailedCount.ShouldBe(1);
        read.LastOutcomeAt.ShouldBe(_clock.UtcNow);
    }

    [Fact]
    public async Task AddOutcome_NeutralVerdict_MovesOnlyTheRecencyMarker()
    {
        var record = await _store.SaveAsync(Input("Neutral record", "neither praise nor blame."), CancellationToken.None);

        await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = record.Id, Verdict = "Neutral", Actor = Actor }, CancellationToken.None);

        var read = await _store.GetAsync(record.Id, CancellationToken.None);
        read.ShouldNotBeNull();
        read.WorkedCount.ShouldBe(0);
        read.FailedCount.ShouldBe(0);
        read.LastOutcomeAt.ShouldBe(_clock.UtcNow);
    }

    [Fact]
    public async Task Save_Rewrite_KeepsTheOutcomeAggregates()
    {
        var saved = await _store.SaveAsync(Input("Stable counts", "a rewrite never revisits the verdicts."), CancellationToken.None);
        await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = saved.Id, Verdict = "Worked", Actor = Actor }, CancellationToken.None);

        _clock.Advance(TimeSpan.FromHours(2));
        await _store.SaveAsync(Input("Stable counts", "rewritten body") with { Id = saved.Id }, CancellationToken.None);

        var read = await _store.GetAsync(saved.Id, CancellationToken.None);
        read.ShouldNotBeNull();
        read.Version.ShouldBe(2);
        read.WorkedCount.ShouldBe(1);
        read.FailedCount.ShouldBe(0);
        read.LastOutcomeAt.ShouldBe(FakeClock.DefaultStart);
    }

    [Fact]
    public async Task Open_DatabaseFromThe071Shape_MigratesColumnsAndRecountsFromEvents()
    {
        var legacyPath = Path.Combine(_directory, "legacy.db");
        var recordId = Guid.NewGuid();
        CreateLegacyDatabase(legacyPath);
        SeedLegacyRecord(legacyPath, recordId);
        SeedLegacyOutcome(legacyPath, recordId, "Worked", "2026-11-20T10:00:00.0000000+00:00");
        SeedLegacyOutcome(legacyPath, recordId, "failed", "2026-11-21T10:00:00.0000000+00:00");

        var migrated = new SqliteKnowledgeStore(legacyPath, _clock);

        var read = await migrated.GetAsync(recordId, CancellationToken.None);
        read.ShouldNotBeNull();
        read.Title.ShouldBe("Legacy survivor");
        read.WorkedCount.ShouldBe(1);
        read.FailedCount.ShouldBe(1);
        read.LastOutcomeAt.ShouldBe(new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero));

        _clock.Advance(TimeSpan.FromHours(5));
        await migrated.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = recordId, Verdict = "Worked", Actor = Actor }, CancellationToken.None);

        (await migrated.GetAsync(recordId, CancellationToken.None)).ShouldNotBeNull()
            .WorkedCount.ShouldBe(2);
    }

    private static void CreateLegacyDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE knowledge_records (
                id TEXT NOT NULL PRIMARY KEY,
                domain TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                tags TEXT NOT NULL,
                source TEXT,
                confidence REAL NOT NULL DEFAULT 0.5,
                actor_alias TEXT NOT NULL,
                actor_vendor TEXT,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                version INTEGER NOT NULL
            );

            CREATE TABLE knowledge_outcomes (
                id TEXT NOT NULL PRIMARY KEY,
                record_id TEXT NOT NULL REFERENCES knowledge_records(id),
                verdict TEXT NOT NULL,
                note TEXT,
                actor_alias TEXT NOT NULL,
                actor_vendor TEXT,
                created_at TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    private static void SeedLegacyRecord(string path, Guid id)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO knowledge_records (id, domain, title, body, tags, source, confidence, actor_alias, actor_vendor, created_at, updated_at, version)
            VALUES ($id, 'dev', 'Legacy survivor', 'written before the outcome columns existed', '[]', NULL, 0.5, 'human', NULL, '2026-11-19T09:00:00.0000000+00:00', '2026-11-19T09:00:00.0000000+00:00', 1);
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.ExecuteNonQuery();
    }

    private static void SeedLegacyOutcome(string path, Guid recordId, string verdict, string createdAt)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO knowledge_outcomes (id, record_id, verdict, note, actor_alias, actor_vendor, created_at)
            VALUES ($id, $record_id, $verdict, NULL, 'human', NULL, $created_at);
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
        command.Parameters.AddWithValue("$record_id", recordId.ToString());
        command.Parameters.AddWithValue("$verdict", verdict);
        command.Parameters.AddWithValue("$created_at", createdAt);
        command.ExecuteNonQuery();
    }

    [Fact]
    public async Task Link_SameTripleTwice_ReturnsTheExistingEdge()
    {
        var from = await _store.SaveAsync(Input("First", "first body"), CancellationToken.None);
        var to = await _store.SaveAsync(Input("Second", "second body"), CancellationToken.None);
        var edge = new KnowledgeEdgeInput { FromId = from.Id, ToId = to.Id, Relation = "supports", Actor = Actor };

        var first = await _store.LinkAsync(edge, CancellationToken.None);
        var second = await _store.LinkAsync(edge, CancellationToken.None);

        second.Id.ShouldBe(first.Id);
        (await _store.GetEdgesAsync(from.Id, CancellationToken.None)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Top_RanksByConfidenceThenRecency_InsideOneDomain()
    {
        var low = await _store.SaveAsync(Input("Low confidence", "body", confidence: 0.2), CancellationToken.None);
        var high = await _store.SaveAsync(Input("High confidence", "body", confidence: 0.9), CancellationToken.None);
        var otherDomain = await _store.SaveAsync(Input("Other tome", "body", domain: "env", confidence: 1.0), CancellationToken.None);
        _clock.Advance(TimeSpan.FromHours(1));
        var fresh = await _store.SaveAsync(Input("Fresh middling", "body", confidence: 0.6), CancellationToken.None);

        var top = await _store.TopAsync(new KnowledgeTopQuery { Domain = "dev" }, CancellationToken.None);

        top.Select(record => record.Id).ShouldBe([high.Id, fresh.Id, low.Id]);
        top.ShouldNotContain(record => record.Id == otherDomain.Id);
    }

    [Fact]
    public async Task Top_Limit_CapsResults()
    {
        foreach (var index in Enumerable.Range(0, 3))
        {
            await _store.SaveAsync(Input($"Top note {index}", "body"), CancellationToken.None);
        }

        (await _store.TopAsync(new KnowledgeTopQuery { Domain = "dev", Limit = 2 }, CancellationToken.None))
            .Count.ShouldBe(2);
    }

    [Fact]
    public async Task Save_RewriteCollisionOnTheSameVersion_TypesTheConflict()
    {
        var saved = await _store.SaveAsync(Input("Contested record", "first body"), CancellationToken.None);
        await using (var connection = new SqliteConnection($"Data Source={_databasePath}"))
        {
            connection.Open();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO knowledge_record_versions (record_id, version, title, body, tags, actor_alias, actor_vendor, saved_at)
                VALUES ($record_id, 1, 'sabotaged', 'another writer already stored version 1', '[]', 'rival', NULL, '2026-11-30T00:00:00.0000000+00:00');
                """;
            command.Parameters.AddWithValue("$record_id", saved.Id.ToString());
            await command.ExecuteNonQueryAsync();
        }

        var rejection = await Should.ThrowAsync<KnowledgeConcurrentWriteException>(() =>
            _store.SaveAsync(Input("Contested record", "rewrite body") with { Id = saved.Id }, CancellationToken.None));

        rejection.Message.ShouldContain(saved.Id.ToString());
        rejection.InnerException.ShouldNotBeNull();
        (await _store.GetAsync(saved.Id, CancellationToken.None)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Save_ConfidenceDefault_RoundTrips()
    {
        var withDefault = await _store.SaveAsync(Input("Default confidence", "body"), CancellationToken.None);
        var explicitHigh = await _store.SaveAsync(Input("Explicit confidence", "body", confidence: 0.95), CancellationToken.None);

        (await _store.GetAsync(withDefault.Id, CancellationToken.None)).ShouldNotBeNull()
            .Confidence.ShouldBe(0.5);
        (await _store.GetAsync(explicitHigh.Id, CancellationToken.None)).ShouldNotBeNull()
            .Confidence.ShouldBe(0.95);
    }

    [Fact]
    public async Task Search_FindsExactAndPrefixMatchesOverTitleAndBody()
    {
        var sqlite = await _store.SaveAsync(Input("SQLite knowledge store", "Records, edges and outcomes live in SQLite with FTS5."), CancellationToken.None);
        var qdrant = await _store.SaveAsync(Input("Qdrant memory store", "Vectors and payload records live in Qdrant."), CancellationToken.None);
        var loopback = await _store.SaveAsync(Input("Loopback bind", "The api stays on the loopback interface.", domain: "env"), CancellationToken.None);

        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "knowledge" }, CancellationToken.None))
            .ShouldHaveSingleItem().Record.Id.ShouldBe(sqlite.Id);
        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "knowl" }, CancellationToken.None))
            .ShouldHaveSingleItem().Record.Id.ShouldBe(sqlite.Id);
        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "vectors" }, CancellationToken.None))
            .ShouldHaveSingleItem().Record.Id.ShouldBe(qdrant.Id);
        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "loopback" }, CancellationToken.None))
            .ShouldHaveSingleItem().Record.Id.ShouldBe(loopback.Id);

        var both = await _store.SearchAsync(new KnowledgeSearchQuery { Text = "records" }, CancellationToken.None);
        both.Select(match => match.Record.Id).ShouldBe([sqlite.Id, qdrant.Id], true);
        both.ShouldAllBe(match => match.Score > 0);
    }

    [Fact]
    public async Task Search_BlankText_ReturnsNoMatches()
    {
        await _store.SaveAsync(Input("Anything", "with searchable words"), CancellationToken.None);

        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "   " }, CancellationToken.None)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_QuotedInput_IsEscapedNotInterpreted()
    {
        await _store.SaveAsync(Input("Plain record", "ordinary body"), CancellationToken.None);

        var matches = await _store.SearchAsync(new KnowledgeSearchQuery { Text = "plain\" AND body NEAR" }, CancellationToken.None);

        matches.ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_DomainFilter_NarrowsResults()
    {
        await _store.SaveAsync(Input("Loopback bind", "The api stays on the loopback interface.", domain: "env"), CancellationToken.None);
        await _store.SaveAsync(Input("SQLite knowledge store", "Records live in SQLite."), CancellationToken.None);

        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "loopback", Domain = "env" }, CancellationToken.None))
            .ShouldHaveSingleItem().Record.Domain.ShouldBe("env");
        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "loopback", Domain = "dev" }, CancellationToken.None))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Search_Limit_CapsResults()
    {
        foreach (var index in Enumerable.Range(0, 3))
        {
            await _store.SaveAsync(Input($"Store note {index}", "every note carries the store word"), CancellationToken.None);
        }

        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "store", Limit = 2 }, CancellationToken.None))
            .Count.ShouldBe(2);
    }

    [Fact]
    public void Database_RunsInWalMode()
    {
        using var connection = new SqliteConnection($"Data Source={_databasePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";

        command.ExecuteScalar().ShouldBe("wal");
    }

    [Fact]
    public async Task Save_ParallelWriters_PersistEveryRecord()
    {
        var saved = await Task.WhenAll(Enumerable.Range(0, 8).Select(index =>
            _store.SaveAsync(Input($"Parallel note {index}", $"writer {index} landed its own row"), CancellationToken.None)));

        foreach (var record in saved)
        {
            (await _store.GetAsync(record.Id, CancellationToken.None)).ShouldNotBeNull();
        }

        (await _store.SearchAsync(new KnowledgeSearchQuery { Text = "writer", Limit = 8 }, CancellationToken.None))
            .Count.ShouldBe(8);
    }

    [Fact]
    public async Task Reopen_SameDatabaseFile_KeepsRecordsReadable()
    {
        var saved = await _store.SaveAsync(Input("Persistent", "survives a store reopen"), CancellationToken.None);

        var reopened = new SqliteKnowledgeStore(_databasePath, _clock);

        (await reopened.GetAsync(saved.Id, CancellationToken.None)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Enumerate_WithoutFilters_StreamsEverythingNewestFirst()
    {
        _clock.MoveTo(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var first = await _store.SaveAsync(Input("First", "earlier row"), CancellationToken.None);
        _clock.MoveTo(new DateTimeOffset(2026, 11, 29, 11, 0, 0, TimeSpan.Zero));
        var second = await _store.SaveAsync(Input("Second", "later row"), CancellationToken.None);

        var records = await Collect(new KnowledgeListQuery());

        records.Select(record => record.Id).ShouldBe([second.Id, first.Id]);
    }

    [Fact]
    public async Task Enumerate_DomainTagActorAndDateFilters_Combine()
    {
        _clock.MoveTo(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
        var pinned = await _store.SaveAsync(Input("Pinned", "stays pinned", domain: "dev"), CancellationToken.None);
        await _store.SaveAsync(Input("Other tome", "wrong domain", domain: "ops"), CancellationToken.None);
        await _store.SaveAsync(Input("Other actor", "wrong writer") with { Actor = HumanActor }, CancellationToken.None);
        await _store.SaveAsync(Input("Other tag", "wrong tag") with { Tags = ["misc"] }, CancellationToken.None);
        _clock.MoveTo(new DateTimeOffset(2026, 11, 29, 11, 0, 0, TimeSpan.Zero));
        await _store.SaveAsync(Input("Too new", "beyond the until bound"), CancellationToken.None);

        var records = await Collect(new KnowledgeListQuery
        {
            Domain = "dev",
            Tags = ["pins"],
            Actor = "gorefiend",
            CreatedAfter = new DateTimeOffset(2026, 11, 28, 0, 0, 0, TimeSpan.Zero),
            CreatedBefore = new DateTimeOffset(2026, 11, 29, 11, 0, 0, TimeSpan.Zero),
        });

        records.Select(record => record.Id).ShouldBe([pinned.Id]);
    }

    [Fact]
    public async Task Enumerate_Limit_CapsTheStream()
    {
        for (var index = 0; index < 4; index++)
        {
            await _store.SaveAsync(Input($"Capped {index}", "one of four"), CancellationToken.None);
        }

        var records = await Collect(new KnowledgeListQuery { Limit = 2 });

        records.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Policy_ReturnsPolicyTaggedRecordsOfOneTomeWithTheirCounts()
    {
        var counted = await _store.SaveAsync(Input("Counted policy", "fails far above worked") with { Tags = ["policy"], Confidence = 0.8 }, CancellationToken.None);
        var healthy = await _store.SaveAsync(Input("Healthy policy", "evenly outcomed") with { Tags = ["policy", "pins"] }, CancellationToken.None);
        var otherTome = await _store.SaveAsync(Input("Other tome policy", "not this domain", domain: "env") with { Tags = ["policy"] }, CancellationToken.None);
        var untagged = await _store.SaveAsync(Input("Untagged", "no policy tag"), CancellationToken.None);
        await OutcomesAsync(counted.Id, ("Worked", 1), ("Failed", 4));
        await OutcomesAsync(healthy.Id, ("Worked", 3), ("Failed", 1));
        await OutcomesAsync(untagged.Id, ("Failed", 9));

        var policy = await _store.PolicyAsync("dev", CancellationToken.None);

        policy.Select(record => record.Id).ShouldBe([counted.Id, healthy.Id]);
        policy.ShouldNotContain(record => record.Id == otherTome.Id);
        var read = policy.Single(record => record.Id == counted.Id);
        read.WorkedCount.ShouldBe(1);
        read.FailedCount.ShouldBe(4);
        read.Confidence.ShouldBe(0.8);
        read.LastOutcomeAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Policy_OrdersWorstFailuresFirstThenConfidence()
    {
        var mild = await _store.SaveAsync(Input("Mild policy", "two failures") with { Tags = ["policy"] }, CancellationToken.None);
        var harsh = await _store.SaveAsync(Input("Harsh policy", "five failures") with { Tags = ["policy"], Confidence = 0.4 }, CancellationToken.None);
        var high = await _store.SaveAsync(Input("High confidence", "one failure each") with { Tags = ["policy"], Confidence = 0.95 }, CancellationToken.None);
        await OutcomesAsync(mild.Id, ("Failed", 2));
        await OutcomesAsync(harsh.Id, ("Failed", 5));
        await OutcomesAsync(high.Id, ("Failed", 1));

        var policy = await _store.PolicyAsync("dev", CancellationToken.None);

        policy.Select(record => record.Id).ShouldBe([harsh.Id, mild.Id, high.Id]);
    }

    [Fact]
    public async Task Policy_BlankDomain_Throws()
    {
        await Should.ThrowAsync<ArgumentException>(() => _store.PolicyAsync(" ", CancellationToken.None));
    }

    private async Task OutcomesAsync(Guid recordId, params (string Verdict, int Times)[] verdicts)
    {
        foreach (var (verdict, times) in verdicts)
        {
            for (var index = 0; index < times; index++)
            {
                await _store.AddOutcomeAsync(new KnowledgeOutcomeInput { RecordId = recordId, Verdict = verdict, Actor = Actor }, CancellationToken.None);
            }
        }
    }

    private async Task<List<KnowledgeRecord>> Collect(KnowledgeListQuery query)
    {
        var records = new List<KnowledgeRecord>();
        await foreach (var record in _store.EnumerateAsync(query, CancellationToken.None))
        {
            records.Add(record);
        }

        return records;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private KnowledgeRecordInput Input(string title, string body, string domain = "dev", string? source = null, double confidence = 0.5) => new()
    {
        Domain = domain,
        Title = title,
        Body = body,
        Tags = ["pins"],
        Source = source,
        Confidence = confidence,
        Actor = Actor,
    };
}
