namespace Grimoire.Core;

public sealed record KnowledgeSearchQuery
{
    public const int DefaultLimit = 10;

    public required string Text { get; init; }

    public string? Domain { get; init; }

    public int Limit { get; init; } = DefaultLimit;
}
