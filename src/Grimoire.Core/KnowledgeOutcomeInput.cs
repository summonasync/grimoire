namespace Grimoire.Core;

public sealed record KnowledgeOutcomeInput
{
    public required Guid RecordId { get; init; }

    public required string Verdict { get; init; }

    public string? Note { get; init; }

    public required MemoryActor Actor { get; init; }
}
