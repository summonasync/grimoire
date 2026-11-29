namespace Grimoire.Core;

public sealed record KnowledgeEdgeInput
{
    public required Guid FromId { get; init; }

    public required Guid ToId { get; init; }

    public required string Relation { get; init; }

    public required MemoryActor Actor { get; init; }
}
