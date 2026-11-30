using System.Runtime.CompilerServices;
using Grimoire.Core;

namespace Grimoire.Mcp.Tests;

internal sealed class FakeKnowledgeStore(FakeClock clock) : IKnowledgeStore
{
    private readonly Dictionary<Guid, KnowledgeRecord> _records = [];

    private readonly Dictionary<Guid, List<KnowledgeRecordVersion>> _versions = [];

    private readonly List<KnowledgeEdge> _edges = [];

    private readonly List<KnowledgeOutcome> _outcomes = [];

    public IReadOnlyCollection<KnowledgeRecord> Records => _records.Values;

    public IReadOnlyCollection<KnowledgeEdge> Edges => _edges;

    public IReadOnlyCollection<KnowledgeOutcome> Outcomes => _outcomes;

    public Task<KnowledgeRecord> SaveAsync(KnowledgeRecordInput input, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var record = input.Id is { } id ? Rewrite(id, input, now) : Create(input, now);
        return Task.FromResult(record);
    }

    public Task<KnowledgeRecord?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        _records.TryGetValue(id, out var record);
        return Task.FromResult(record);
    }

    public Task<KnowledgeRecord?> FindBySourceAsync(string source, CancellationToken cancellationToken)
    {
        var match = _records.Values.FirstOrDefault(record => record.Source == source);
        return Task.FromResult(match);
    }

    public async IAsyncEnumerable<KnowledgeRecord> EnumerateAsync(
        KnowledgeListQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var record in Matching(query))
        {
            yield return record;
        }
    }

    private IEnumerable<KnowledgeRecord> Matching(KnowledgeListQuery query) => _records.Values
        .Where(record => query.Domain is null || record.Domain == query.Domain)
        .Where(record => query.Actor is null || record.Actor.Alias == query.Actor)
        .Where(record => query.Tags.All(tag => record.Tags.Contains(tag)))
        .Where(record => query.CreatedAfter is null || record.CreatedAt >= query.CreatedAfter)
        .Where(record => query.CreatedBefore is null || record.CreatedAt < query.CreatedBefore)
        .OrderByDescending(record => record.CreatedAt)
        .ThenByDescending(record => record.Id);

    public Task<IReadOnlyList<KnowledgeRecordVersion>> GetVersionsAsync(Guid id, CancellationToken cancellationToken)
    {
        _versions.TryGetValue(id, out var versions);
        return Task.FromResult<IReadOnlyList<KnowledgeRecordVersion>>(versions?.ToList() ?? []);
    }

    public Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(KnowledgeSearchQuery query, CancellationToken cancellationToken)
    {
        var terms = query.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matches = _records.Values
            .Where(record => query.Domain is null || record.Domain == query.Domain)
            .Select(record => (Record: record, Score: Score(record, terms)))
            .Where(pair => pair.Score > 0)
            .OrderByDescending(pair => pair.Score)
            .ThenByDescending(pair => pair.Record.UpdatedAt)
            .Take(query.Limit > 0 ? query.Limit : KnowledgeSearchQuery.DefaultLimit)
            .Select(pair => new KnowledgeMatch { Record = pair.Record, Score = pair.Score })
            .ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeMatch>>(matches);
    }

    public Task<IReadOnlyList<KnowledgeRecord>> TopAsync(KnowledgeTopQuery query, CancellationToken cancellationToken)
    {
        var records = _records.Values
            .Where(record => record.Domain == query.Domain)
            .OrderByDescending(record => record.Confidence)
            .ThenByDescending(record => record.UpdatedAt)
            .Take(query.Limit > 0 ? query.Limit : KnowledgeSearchQuery.DefaultLimit)
            .ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeRecord>>(records);
    }

    public Task<IReadOnlyList<KnowledgeRecord>> PolicyAsync(string domain, CancellationToken cancellationToken)
    {
        var records = _records.Values
            .Where(record => record.Domain == domain)
            .Where(record => record.Tags.Contains(KnowledgeTags.Policy))
            .OrderByDescending(record => record.FailedCount)
            .ThenByDescending(record => record.Confidence)
            .ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeRecord>>(records);
    }

    public Task<KnowledgeEdge> LinkAsync(KnowledgeEdgeInput edge, CancellationToken cancellationToken)
    {
        RejectMissing([edge.FromId, edge.ToId]);
        var existing = _edges.FirstOrDefault(candidate =>
            candidate.FromId == edge.FromId && candidate.ToId == edge.ToId && candidate.Relation == edge.Relation);
        if (existing is not null)
        {
            return Task.FromResult(existing);
        }

        var linked = new KnowledgeEdge
        {
            Id = Guid.NewGuid(),
            FromId = edge.FromId,
            ToId = edge.ToId,
            Relation = edge.Relation,
            Actor = edge.Actor,
            CreatedAt = clock.UtcNow,
        };
        _edges.Add(linked);
        return Task.FromResult(linked);
    }

    public Task<IReadOnlyList<KnowledgeEdge>> GetEdgesAsync(Guid id, CancellationToken cancellationToken)
    {
        var edges = _edges
            .Where(edge => edge.FromId == id || edge.ToId == id)
            .OrderByDescending(edge => edge.CreatedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeEdge>>(edges);
    }

    public Task<KnowledgeOutcome> AddOutcomeAsync(KnowledgeOutcomeInput outcome, CancellationToken cancellationToken)
    {
        if (!_records.TryGetValue(outcome.RecordId, out var tracked))
        {
            throw new KnowledgeRecordNotFoundException(outcome.RecordId);
        }

        var recorded = new KnowledgeOutcome
        {
            Id = Guid.NewGuid(),
            RecordId = outcome.RecordId,
            Verdict = outcome.Verdict,
            Note = outcome.Note,
            Actor = outcome.Actor,
            CreatedAt = clock.UtcNow,
        };
        _outcomes.Add(recorded);
        _records[outcome.RecordId] = tracked with
        {
            WorkedCount = tracked.WorkedCount + (recorded.Verdict.Equals("Worked", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
            FailedCount = tracked.FailedCount + (recorded.Verdict.Equals("Failed", StringComparison.OrdinalIgnoreCase) ? 1 : 0),
            LastOutcomeAt = recorded.CreatedAt,
        };
        return Task.FromResult(recorded);
    }

    public Task<IReadOnlyList<KnowledgeOutcome>> GetOutcomesAsync(Guid id, CancellationToken cancellationToken)
    {
        var outcomes = _outcomes
            .Where(outcome => outcome.RecordId == id)
            .OrderByDescending(outcome => outcome.CreatedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeOutcome>>(outcomes);
    }

    private KnowledgeRecord Create(KnowledgeRecordInput input, DateTimeOffset now)
    {
        var created = new KnowledgeRecord
        {
            Id = Guid.NewGuid(),
            Domain = input.Domain,
            Title = input.Title,
            Body = input.Body,
            Tags = input.Tags,
            Source = input.Source,
            Confidence = input.Confidence,
            Actor = input.Actor,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1,
        };
        _records[created.Id] = created;
        return created;
    }

    private KnowledgeRecord Rewrite(Guid id, KnowledgeRecordInput input, DateTimeOffset now)
    {
        if (!_records.TryGetValue(id, out var current))
        {
            throw new KnowledgeRecordNotFoundException(id);
        }

        if (!_versions.TryGetValue(id, out var history))
        {
            history = [];
        }

        _versions[id] = [.. history, Snapshot(current, now)];
        var updated = current with
        {
            Domain = input.Domain,
            Title = input.Title,
            Body = input.Body,
            Tags = input.Tags,
            Source = input.Source,
            Confidence = input.Confidence,
            Actor = input.Actor,
            UpdatedAt = now,
            Version = current.Version + 1,
        };
        _records[id] = updated;
        return updated;
    }

    private static KnowledgeRecordVersion Snapshot(KnowledgeRecord current, DateTimeOffset savedAt) => new()
    {
        RecordId = current.Id,
        Version = current.Version,
        Title = current.Title,
        Body = current.Body,
        Tags = current.Tags,
        Actor = current.Actor,
        SavedAt = savedAt,
    };

    private void RejectMissing(IReadOnlyList<Guid> endpoints)
    {
        var missing = endpoints.Where(id => !_records.ContainsKey(id)).Distinct().ToList();
        if (missing.Count > 0)
        {
            throw new KnowledgeDanglingReferenceException(
                $"Knowledge edge endpoints do not exist: {string.Join(", ", missing)}");
        }
    }

    private static double Score(KnowledgeRecord record, string[] terms)
    {
        var haystack = $"{record.Title} {record.Body}";
        return terms.Count(term => haystack.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
