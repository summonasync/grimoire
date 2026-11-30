namespace Grimoire.Mcp.Projections;

internal sealed record KnowledgeVersionView
{
    public required int Version { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public required string Actor { get; init; }

    public required DateTimeOffset SavedAt { get; init; }
}
