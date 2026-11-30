namespace Grimoire.Api.Contracts;

public sealed record PromoteKnowledgeRequest
{
    public required Guid SourceMemoryId { get; init; }

    public string? Tome { get; init; }

    public string? Title { get; init; }

    public string? Body { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public double? Confidence { get; init; }
}
