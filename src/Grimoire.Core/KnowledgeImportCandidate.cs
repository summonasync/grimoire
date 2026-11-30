namespace Grimoire.Core;

public sealed record KnowledgeImportCandidate
{
    public required Guid MemoryId { get; init; }

    public required string Tome { get; init; }

    public required string Title { get; init; }

    public required int BodyChars { get; init; }

    public required string Provenance { get; init; }
}
