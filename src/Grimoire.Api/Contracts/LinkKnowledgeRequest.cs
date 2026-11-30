namespace Grimoire.Api.Contracts;

public sealed record LinkKnowledgeRequest
{
    public required Guid ToId { get; init; }

    public required string Relation { get; init; }
}
