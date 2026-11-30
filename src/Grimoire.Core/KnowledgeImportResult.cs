namespace Grimoire.Core;

public sealed record KnowledgeImportResult
{
    public required bool Applied { get; init; }

    public required KnowledgeImportCounts Counts { get; init; }

    public IReadOnlyList<KnowledgeImportCandidate> Candidates { get; init; } = [];

    public IReadOnlyList<KnowledgeImportFailure> Failures { get; init; } = [];
}
