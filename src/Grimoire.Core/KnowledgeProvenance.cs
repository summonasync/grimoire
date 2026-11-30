namespace Grimoire.Core;

public static class KnowledgeProvenance
{
    public const string MemoryScheme = "memory://";

    public static string ForMemory(Guid memoryId) => $"{MemoryScheme}{memoryId}";

    public static bool TryMemoryId(string? source, out Guid memoryId)
    {
        memoryId = Guid.Empty;
        return source is not null
            && source.StartsWith(MemoryScheme, StringComparison.Ordinal)
            && Guid.TryParseExact(source[MemoryScheme.Length..], "D", out memoryId);
    }
}
