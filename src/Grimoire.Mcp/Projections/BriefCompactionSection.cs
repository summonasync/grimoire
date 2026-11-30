using System.Text.Json.Serialization;

namespace Grimoire.Mcp.Projections;

internal sealed record BriefCompactionSection
{
    public required long PendingEntries { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ReflectionDue { get; init; }
}
