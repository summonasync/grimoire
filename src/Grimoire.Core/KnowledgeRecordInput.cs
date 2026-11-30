namespace Grimoire.Core;

public sealed record KnowledgeRecordInput
{
    public Guid? Id { get; init; }

    public required string Domain { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Source { get; init; }

    public double Confidence { get; init; } = 0.5;

    public required MemoryActor Actor { get; init; }
}
