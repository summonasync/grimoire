using System.Globalization;
using System.Text.Json;
using Grimoire.Core;
using Microsoft.Data.Sqlite;

namespace Grimoire.Infrastructure.Knowledge;

internal static class KnowledgeRowMapper
{
    public static KnowledgeRecord Record(SqliteDataReader reader)
    {
        var id = reader.GetString(reader.GetOrdinal("id"));
        return new KnowledgeRecord
        {
            Id = Guid.Parse(id),
            Domain = reader.GetString(reader.GetOrdinal("domain")),
            Title = reader.GetString(reader.GetOrdinal("title")),
            Body = reader.GetString(reader.GetOrdinal("body")),
            Tags = ReadTags(reader),
            Source = ReadOptional(reader, "source"),
            Confidence = reader.GetDouble(reader.GetOrdinal("confidence")),
            Actor = ReadActor(reader),
            CreatedAt = ReadMoment(reader, "created_at"),
            UpdatedAt = ReadMoment(reader, "updated_at"),
            Version = reader.GetInt32(reader.GetOrdinal("version")),
            WorkedCount = reader.GetInt32(reader.GetOrdinal("worked_count")),
            FailedCount = reader.GetInt32(reader.GetOrdinal("failed_count")),
            LastOutcomeAt = ReadOptionalMoment(reader, "last_outcome_at"),
        };
    }

    public static KnowledgeRecordVersion Version(SqliteDataReader reader)
    {
        return new KnowledgeRecordVersion
        {
            RecordId = Guid.Parse(reader.GetString(reader.GetOrdinal("record_id"))),
            Version = reader.GetInt32(reader.GetOrdinal("version")),
            Title = reader.GetString(reader.GetOrdinal("title")),
            Body = reader.GetString(reader.GetOrdinal("body")),
            Tags = ReadTags(reader),
            Actor = ReadActor(reader),
            SavedAt = ReadMoment(reader, "saved_at"),
        };
    }

    public static KnowledgeEdge Edge(SqliteDataReader reader)
    {
        return new KnowledgeEdge
        {
            Id = Guid.Parse(reader.GetString(reader.GetOrdinal("id"))),
            FromId = Guid.Parse(reader.GetString(reader.GetOrdinal("from_id"))),
            ToId = Guid.Parse(reader.GetString(reader.GetOrdinal("to_id"))),
            Relation = reader.GetString(reader.GetOrdinal("relation")),
            Actor = ReadActor(reader),
            CreatedAt = ReadMoment(reader, "created_at"),
        };
    }

    public static KnowledgeOutcome Outcome(SqliteDataReader reader)
    {
        return new KnowledgeOutcome
        {
            Id = Guid.Parse(reader.GetString(reader.GetOrdinal("id"))),
            RecordId = Guid.Parse(reader.GetString(reader.GetOrdinal("record_id"))),
            Verdict = reader.GetString(reader.GetOrdinal("verdict")),
            Note = ReadOptional(reader, "note"),
            Actor = ReadActor(reader),
            CreatedAt = ReadMoment(reader, "created_at"),
        };
    }

    public static string TagsToJson(IReadOnlyList<string> tags) =>
        JsonSerializer.Serialize(tags);

    private static string[] ReadTags(SqliteDataReader reader)
    {
        var json = reader.GetString(reader.GetOrdinal("tags"));
        return JsonSerializer.Deserialize<string[]>(json) ?? [];
    }

    private static MemoryActor ReadActor(SqliteDataReader reader)
    {
        var alias = reader.GetString(reader.GetOrdinal("actor_alias"));
        var vendor = ReadOptional(reader, "actor_vendor");
        return new MemoryActor(alias, vendor);
    }

    private static DateTimeOffset ReadMoment(SqliteDataReader reader, string column)
    {
        var text = reader.GetString(reader.GetOrdinal(column));
        return DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }

    private static DateTimeOffset? ReadOptionalMoment(SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal)
            ? null
            : DateTimeOffset.Parse(reader.GetString(ordinal), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }

    private static string? ReadOptional(SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
