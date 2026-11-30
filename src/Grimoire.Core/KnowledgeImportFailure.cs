namespace Grimoire.Core;

public sealed record KnowledgeImportFailure
{
    public required Guid MemoryId { get; init; }

    public required string Message { get; init; }
}
