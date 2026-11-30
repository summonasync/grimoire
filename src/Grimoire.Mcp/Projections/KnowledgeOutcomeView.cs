namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeOutcomeView
{
    public required Guid Id { get; init; }

    public required Guid RecordId { get; init; }

    public required string Verdict { get; init; }

    public string? Note { get; init; }

    public required string Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
