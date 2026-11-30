namespace Grimoire.Core;

public sealed record KnowledgeListQuery
{
    public string? Domain { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Actor { get; init; }

    public DateTimeOffset? CreatedAfter { get; init; }

    public DateTimeOffset? CreatedBefore { get; init; }

    public int? Limit { get; init; }
}
