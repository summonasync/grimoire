namespace Grimoire.Core;

public sealed class KnowledgeSourceMemoryNotFoundException(Guid memoryId)
    : Exception($"Source memory '{memoryId}' does not exist.");
