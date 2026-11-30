namespace Grimoire.Core;

public sealed record KnowledgeImportCounts
{
    public required int Considered { get; init; }

    public required int Imported { get; init; }

    public required int Skipped { get; init; }

    public required int Errors { get; init; }
}
