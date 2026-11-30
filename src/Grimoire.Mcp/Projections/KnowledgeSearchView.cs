namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeSearchView
{
    public required string Tome { get; init; }

    public required IReadOnlyList<KnowledgeSearchHit> Matches { get; init; }

    public required int Count { get; init; }
}
