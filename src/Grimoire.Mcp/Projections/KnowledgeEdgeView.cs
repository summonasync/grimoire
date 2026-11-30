namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeEdgeView
{
    public required Guid Id { get; init; }

    public required Guid FromId { get; init; }

    public required Guid ToId { get; init; }

    public required string Relation { get; init; }

    public required string Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
