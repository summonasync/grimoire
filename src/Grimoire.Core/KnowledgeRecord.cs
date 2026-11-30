namespace Grimoire.Core;

public sealed record KnowledgeRecord
{
    public required Guid Id { get; init; }

    public required string Domain { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Source { get; init; }

    public double Confidence { get; init; } = 0.5;

    public required MemoryActor Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    public required int Version { get; init; }

    public int WorkedCount { get; init; }

    public int FailedCount { get; init; }

    public DateTimeOffset? LastOutcomeAt { get; init; }
}
