namespace Grimoire.Core;

public interface IKnowledgeStore
{
    Task<KnowledgeRecord> SaveAsync(KnowledgeRecordInput input, CancellationToken cancellationToken);

    Task<KnowledgeRecord?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<KnowledgeRecord?> FindBySourceAsync(string source, CancellationToken cancellationToken);

    IAsyncEnumerable<KnowledgeRecord> EnumerateAsync(KnowledgeListQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeRecordVersion>> GetVersionsAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(KnowledgeSearchQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeRecord>> TopAsync(KnowledgeTopQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeRecord>> PolicyAsync(string domain, CancellationToken cancellationToken);

    Task<KnowledgeEdge> LinkAsync(KnowledgeEdgeInput edge, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeEdge>> GetEdgesAsync(Guid id, CancellationToken cancellationToken);

    Task<KnowledgeOutcome> AddOutcomeAsync(KnowledgeOutcomeInput outcome, CancellationToken cancellationToken);

    Task<IReadOnlyList<KnowledgeOutcome>> GetOutcomesAsync(Guid id, CancellationToken cancellationToken);
}
