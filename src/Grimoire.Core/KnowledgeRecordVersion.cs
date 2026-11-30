namespace Grimoire.Core;

public sealed record KnowledgeRecordVersion
{
    public required Guid RecordId { get; init; }

    public required int Version { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public required MemoryActor Actor { get; init; }

    public required DateTimeOffset SavedAt { get; init; }
}
