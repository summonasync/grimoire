namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeTopView
{
    public required string Tome { get; init; }

    public required IReadOnlyList<KnowledgeRecordView> Records { get; init; }

    public required int Count { get; init; }
}
