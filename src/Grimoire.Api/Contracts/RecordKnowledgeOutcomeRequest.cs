namespace Grimoire.Api.Contracts;

public sealed record RecordKnowledgeOutcomeRequest
{
    public required string Verdict { get; init; }

    public string? Note { get; init; }
}
