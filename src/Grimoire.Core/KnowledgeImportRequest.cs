namespace Grimoire.Core;

public sealed record KnowledgeImportRequest
{
    public required MemoryActor Actor { get; init; }

    public string? Tome { get; init; }

    public bool Apply { get; init; }
}
