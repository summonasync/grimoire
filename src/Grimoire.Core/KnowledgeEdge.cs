namespace Grimoire.Core;

public sealed record KnowledgeEdge
{
    public required Guid Id { get; init; }

    public required Guid FromId { get; init; }

    public required Guid ToId { get; init; }

    public required string Relation { get; init; }

    public required MemoryActor Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
