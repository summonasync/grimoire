namespace Grimoire.Core;

public sealed record KnowledgeTopQuery
{
    public required string Domain { get; init; }

    public int Limit { get; init; } = KnowledgeSearchQuery.DefaultLimit;
}
