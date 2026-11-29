namespace Grimoire.Core;

public sealed record KnowledgeMatch
{
    public required KnowledgeRecord Record { get; init; }

    public required double Score { get; init; }
}
