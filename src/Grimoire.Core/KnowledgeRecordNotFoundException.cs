namespace Grimoire.Core;

public sealed class KnowledgeRecordNotFoundException(Guid id)
    : Exception($"Knowledge record '{id}' does not exist.");
