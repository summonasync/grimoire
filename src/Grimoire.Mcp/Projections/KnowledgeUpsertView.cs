namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeUpsertView
{
    public required Guid Id { get; init; }

    public required string Tome { get; init; }

    public required string Title { get; init; }

    public required int Version { get; init; }

    public required double Confidence { get; init; }

    public required string Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    public IReadOnlyList<NearDuplicateView>? NearDuplicates { get; init; }
}
