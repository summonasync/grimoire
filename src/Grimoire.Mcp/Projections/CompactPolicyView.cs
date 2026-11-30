namespace Grimoire.Mcp.Projections;

internal sealed record CompactPolicyView
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public required int WorkedCount { get; init; }

    public required int FailedCount { get; init; }

    public required double Confidence { get; init; }
}
