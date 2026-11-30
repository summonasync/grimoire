namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeGetView
{
    public required KnowledgeRecordFullView Record { get; init; }

    public required IReadOnlyList<KnowledgeVersionView> Versions { get; init; }

    public required IReadOnlyList<KnowledgeEdgeView> Edges { get; init; }

    public required IReadOnlyList<KnowledgeOutcomeView> Outcomes { get; init; }
}
