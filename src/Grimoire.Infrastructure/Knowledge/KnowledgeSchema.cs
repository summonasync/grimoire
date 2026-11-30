using Grimoire.Core;
using Microsoft.Data.Sqlite;

namespace Grimoire.Infrastructure.Knowledge;

internal static class KnowledgeSchema
{
    private const string FtsProbe = """
        CREATE VIRTUAL TABLE temp.knowledge_fts_probe USING fts5(text);
        DROP TABLE temp.knowledge_fts_probe;
        """;

    private static readonly (string Name, string Definition)[] OutcomeColumns =
    [
        ("worked_count", "INTEGER NOT NULL DEFAULT 0"),
        ("failed_count", "INTEGER NOT NULL DEFAULT 0"),
        ("last_outcome_at", "TEXT NULL"),
    ];

    private const string Tables = """
        CREATE TABLE IF NOT EXISTS knowledge_records (
            id TEXT NOT NULL PRIMARY KEY,
            domain TEXT NOT NULL,
            title TEXT NOT NULL,
            body TEXT NOT NULL,
            tags TEXT NOT NULL,
            source TEXT,
            confidence REAL NOT NULL DEFAULT 0.5,
            actor_alias TEXT NOT NULL,
            actor_vendor TEXT,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            version INTEGER NOT NULL,
            worked_count INTEGER NOT NULL DEFAULT 0,
            failed_count INTEGER NOT NULL DEFAULT 0,
            last_outcome_at TEXT NULL
        );

        CREATE TABLE IF NOT EXISTS knowledge_record_versions (
            record_id TEXT NOT NULL REFERENCES knowledge_records(id),
            version INTEGER NOT NULL,
            title TEXT NOT NULL,
            body TEXT NOT NULL,
            tags TEXT NOT NULL,
            actor_alias TEXT NOT NULL,
            actor_vendor TEXT,
            saved_at TEXT NOT NULL,
            PRIMARY KEY (record_id, version)
        );

        CREATE TABLE IF NOT EXISTS knowledge_edges (
            id TEXT NOT NULL PRIMARY KEY,
            from_id TEXT NOT NULL REFERENCES knowledge_records(id),
            to_id TEXT NOT NULL REFERENCES knowledge_records(id),
            relation TEXT NOT NULL,
            actor_alias TEXT NOT NULL,
            actor_vendor TEXT,
            created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS knowledge_outcomes (
            id TEXT NOT NULL PRIMARY KEY,
            record_id TEXT NOT NULL REFERENCES knowledge_records(id),
            verdict TEXT NOT NULL,
            note TEXT,
            actor_alias TEXT NOT NULL,
            actor_vendor TEXT,
            created_at TEXT NOT NULL
        );

        CREATE VIRTUAL TABLE IF NOT EXISTS knowledge_fts USING fts5(
            record_id UNINDEXED,
            title,
            body,
            tokenize = 'unicode61'
        );

        CREATE INDEX IF NOT EXISTS knowledge_records_domain ON knowledge_records(domain);
        CREATE INDEX IF NOT EXISTS knowledge_records_source ON knowledge_records(source);
        CREATE INDEX IF NOT EXISTS knowledge_edges_from ON knowledge_edges(from_id);
        CREATE INDEX IF NOT EXISTS knowledge_edges_to ON knowledge_edges(to_id);
        CREATE INDEX IF NOT EXISTS knowledge_outcomes_record ON knowledge_outcomes(record_id);
        """;

    public static void Ensure(SqliteConnection connection)
    {
        ExecutePragmas(connection, "PRAGMA journal_mode = WAL;");
        ProbeFts5(connection);
        ExecutePragmas(connection, Tables);
        AddOutcomeColumns(connection);
    }

    private static void AddOutcomeColumns(SqliteConnection connection)
    {
        var present = ColumnNames(connection);
        var migrated = false;
        foreach (var (name, definition) in OutcomeColumns)
        {
            if (present.Contains(name))
            {
                continue;
            }

            ExecutePragmas(connection, $"ALTER TABLE knowledge_records ADD COLUMN {name} {definition};");
            migrated = true;
        }

        if (migrated)
        {
            RecountOutcomeAggregates(connection);
        }
    }

    private static void RecountOutcomeAggregates(SqliteConnection connection)
    {
        ExecutePragmas(connection, """
            UPDATE knowledge_records
            SET worked_count = (SELECT COUNT(*) FROM knowledge_outcomes WHERE record_id = knowledge_records.id AND verdict = 'Worked' COLLATE NOCASE),
                failed_count = (SELECT COUNT(*) FROM knowledge_outcomes WHERE record_id = knowledge_records.id AND verdict = 'Failed' COLLATE NOCASE),
                last_outcome_at = (SELECT MAX(created_at) FROM knowledge_outcomes WHERE record_id = knowledge_records.id);
            """);
    }

    private static HashSet<string> ColumnNames(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(knowledge_records);";
        using var reader = command.ExecuteReader();
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read())
        {
            names.Add(reader.GetString(1));
        }

        return names;
    }

    private static void ProbeFts5(SqliteConnection connection)
    {
        try
        {
            ExecutePragmas(connection, FtsProbe);
        }
        catch (SqliteException ex)
        {
            throw new KnowledgeFtsUnavailableException(ex);
        }
    }

    private static void ExecutePragmas(SqliteConnection connection, string script)
    {
        using var command = connection.CreateCommand();
        command.CommandText = script;
        command.ExecuteNonQuery();
    }
}
