namespace Grimoire.Infrastructure.Knowledge;

public sealed class KnowledgeFtsUnavailableException(Exception inner)
    : Exception("The SQLite build in use has no FTS5 module; the knowledge store needs it for search. " +
                "Use the native library bundled with Microsoft.Data.Sqlite or an FTS5-enabled build.", inner);
