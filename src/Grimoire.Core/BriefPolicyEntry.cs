namespace Grimoire.Core;

public sealed record BriefPolicyEntry
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public required bool Truncated { get; init; }

    public required double Confidence { get; init; }

    public required int WorkedCount { get; init; }

    public required int FailedCount { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }
}
