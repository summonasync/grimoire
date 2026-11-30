using Grimoire.Core;

namespace Grimoire.Mcp.Projections;

internal sealed record BriefPolicySection
{
    public required string Note { get; init; }

    public required BriefSectionState State { get; init; }

    public required IReadOnlyList<BriefPolicyItem> Items { get; init; }
}
