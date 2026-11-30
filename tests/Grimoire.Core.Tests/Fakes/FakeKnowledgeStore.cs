using System.Runtime.CompilerServices;
using Grimoire.Core;

namespace Grimoire.Core.Tests.Fakes;

public sealed class FakeKnowledgeStore(FakeClock clock) : IKnowledgeStore
{
    private readonly Dictionary<Guid, KnowledgeRecord> _records = [];

    public List<KnowledgeRecordInput> Saves { get; } = [];

    public Exception? SaveFailure { get; set; }

    public void Seed(KnowledgeRecord record) => _records[record.Id] = record;

    public Task<KnowledgeRecord> SaveAsync(KnowledgeRecordInput input, CancellationToken cancellationToken)
    {
        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        Saves.Add(input);
        var record = new KnowledgeRecord
        {
            Id = input.Id ?? Guid.NewGuid(),
            Domain = input.Domain,
            Title = input.Title,
            Body = input.Body,
            Tags = input.Tags,
            Source = input.Source,
            Confidence = input.Confidence,
            Actor = input.Actor,
            CreatedAt = clock.UtcNow,
            UpdatedAt = clock.UtcNow,
            Version = 1,
        };
        _records[record.Id] = record;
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

    public Task<IReadOnlyList<KnowledgeRecordVersion>> GetVersionsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeRecordVersion>>([]);

    public Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(KnowledgeSearchQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeMatch>>([]);

    public Task<IReadOnlyList<KnowledgeRecord>> TopAsync(KnowledgeTopQuery query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeRecord>>([]);

    public Task<IReadOnlyList<KnowledgeRecord>> PolicyAsync(string domain, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeRecord>>(_records.Values
            .Where(record => record.Domain == domain)
            .Where(record => record.Tags.Contains(KnowledgeTags.Policy))
            .OrderByDescending(record => record.FailedCount)
            .ThenByDescending(record => record.Confidence)
            .ToList());

    public Task<KnowledgeEdge> LinkAsync(KnowledgeEdgeInput edge, CancellationToken cancellationToken) =>
        Task.FromResult(new KnowledgeEdge
        {
            Id = Guid.NewGuid(),
            FromId = edge.FromId,
            ToId = edge.ToId,
            Relation = edge.Relation,
            Actor = edge.Actor,
            CreatedAt = clock.UtcNow,
        });

    public Task<IReadOnlyList<KnowledgeEdge>> GetEdgesAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeEdge>>([]);

    public Task<KnowledgeOutcome> AddOutcomeAsync(KnowledgeOutcomeInput outcome, CancellationToken cancellationToken) =>
        Task.FromResult(new KnowledgeOutcome
        {
            Id = Guid.NewGuid(),
            RecordId = outcome.RecordId,
            Verdict = outcome.Verdict,
            Note = outcome.Note,
            Actor = outcome.Actor,
            CreatedAt = clock.UtcNow,
        });

    public Task<IReadOnlyList<KnowledgeOutcome>> GetOutcomesAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<KnowledgeOutcome>>([]);
}
