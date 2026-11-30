namespace Grimoire.Core;

public sealed class KnowledgeConcurrentWriteException(Guid id, Exception inner)
    : Exception(
        $"Knowledge record '{id}' was written by another caller while this call was in flight. " +
        "Read the record again and retry against its current version.", inner);
