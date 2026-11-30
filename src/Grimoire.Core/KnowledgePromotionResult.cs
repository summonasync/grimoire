namespace Grimoire.Core;

public sealed record KnowledgePromotionResult
{
    public required KnowledgeRecord Record { get; init; }

    public IReadOnlyList<NearMatch> NearMatches { get; init; } = [];
}
