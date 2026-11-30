using Grimoire.Core;

namespace Grimoire.Mcp.Projections;

internal static class KnowledgeViews
{
    public static KnowledgeRecordView Record(KnowledgeRecord record) => new()
    {
        Id = record.Id,
        Tome = record.Domain,
        Title = record.Title,
        Tags = record.Tags,
        Source = record.Source,
        Confidence = record.Confidence,
        Actor = record.Actor.ToString(),
        CreatedAt = record.CreatedAt,
        UpdatedAt = record.UpdatedAt,
        Version = record.Version,
        WorkedCount = Outcomed(record) ? record.WorkedCount : null,
        FailedCount = Outcomed(record) ? record.FailedCount : null,
        LastOutcomeAt = record.LastOutcomeAt,
    };

    public static KnowledgeSearchHit Hit(KnowledgeMatch match) => new()
    {
        Id = match.Record.Id,
        Tome = match.Record.Domain,
        Title = match.Record.Title,
        Tags = match.Record.Tags,
        Source = match.Record.Source,
        Confidence = match.Record.Confidence,
        Actor = match.Record.Actor.ToString(),
        CreatedAt = match.Record.CreatedAt,
        UpdatedAt = match.Record.UpdatedAt,
        Version = match.Record.Version,
        Score = match.Score,
    };

    public static KnowledgeRecordFullView Full(KnowledgeRecord record) => new()
    {
        Id = record.Id,
        Tome = record.Domain,
        Title = record.Title,
        Body = record.Body,
        Tags = record.Tags,
        Source = record.Source,
        Confidence = record.Confidence,
        Actor = record.Actor.ToString(),
        CreatedAt = record.CreatedAt,
        UpdatedAt = record.UpdatedAt,
        Version = record.Version,
        WorkedCount = Outcomed(record) ? record.WorkedCount : null,
        FailedCount = Outcomed(record) ? record.FailedCount : null,
        LastOutcomeAt = record.LastOutcomeAt,
    };

    private static bool Outcomed(KnowledgeRecord record) => record.LastOutcomeAt is not null;

    public static KnowledgeVersionView Version(KnowledgeRecordVersion version) => new()
    {
        Version = version.Version,
        Title = version.Title,
        Body = version.Body,
        Tags = version.Tags,
        Actor = version.Actor.ToString(),
        SavedAt = version.SavedAt,
    };

    public static KnowledgeEdgeView Edge(KnowledgeEdge edge) => new()
    {
        Id = edge.Id,
        FromId = edge.FromId,
        ToId = edge.ToId,
        Relation = edge.Relation,
        Actor = edge.Actor.ToString(),
        CreatedAt = edge.CreatedAt,
    };

    public static KnowledgeOutcomeView Outcome(KnowledgeOutcome outcome) => new()
    {
        Id = outcome.Id,
        RecordId = outcome.RecordId,
        Verdict = outcome.Verdict,
        Note = outcome.Note,
        Actor = outcome.Actor.ToString(),
        CreatedAt = outcome.CreatedAt,
    };
}
