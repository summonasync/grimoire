namespace Grimoire.Api.Contracts;

public sealed record UpsertKnowledgeRequest
{
    public required string Title { get; init; }

    public required string Body { get; init; }

    public string? Tome { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? Source { get; init; }

    public double Confidence { get; init; } = 0.5;

    public Guid? Id { get; init; }
}
