using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeUpsertTool(
    IKnowledgeStore knowledge,
    KnowledgePromotionService promotion,
    MemoryActorProvider actors)
{
    public const string Name = "kn_upsert";

    public const string Title = "Create or rewrite a knowledge record";

    public const string Description =
        "Create or rewrite a knowledge record - the canon store for standing facts; a rewrite bumps the version and keeps the old one readable. " +
        "sourceMemoryId switches to the promote-path: provenance memory://id is stamped and memory nearDuplicates come back as a warning that never blocks.";

    public Task<CallToolResult> Upsert(
        [Description("Short title of the fact.")]
        string title,
        [Description("The fact itself, self-contained and understandable without this conversation.")]
        string body,
        [Description("Tome namespace to store in; omit for your resolved tome; the response echoes where it landed.")]
        string? tome = null,
        [Description("Optional free-form tags.")]
        string[]? tags = null,
        [Description("Optional free-text provenance; promoting stamps memory://<id> itself.")]
        string? source = null,
        [Description("Promote: id of the source memory record; it stays Active and untouched.")]
        string? sourceMemoryId = null,
        [Description("0..1, default 0.5 - how settled the fact is; kn_top ranks on it.")]
        double confidence = 0.5,
        [Description("Guid string of the record to rewrite (bumps the version); omit to create a new record.")]
        string? id = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"title: '{title}' must not be empty or whitespace.",
                nameof(title)).NothingApplied()));
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"body: '{body}' must not be empty or whitespace.",
                nameof(body)).NothingApplied()));
        }

        if (!double.IsFinite(confidence) || confidence is < 0 or > 1)
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"confidence must be a finite number within 0..1 - got '{confidence}'.",
                nameof(confidence)).NothingApplied()));
        }

        Guid? recordId = null;
        if (id is not null)
        {
            if (!Guid.TryParseExact(id, "D", out var parsed))
            {
                return Task.FromResult(ToolResults.Failure(new ToolError(
                    ToolErrorCodes.InvalidRequest,
                    $"id: '{id}' is not a canonical UUID - pass the id exactly as returned by a previous kn_ call.",
                    nameof(id)).NothingApplied()));
            }

            recordId = parsed;
        }

        Guid? promoteFrom = null;
        if (sourceMemoryId is not null)
        {
            if (!Guid.TryParseExact(sourceMemoryId, "D", out var parsedMemory))
            {
                return Task.FromResult(ToolResults.Failure(new ToolError(
                    ToolErrorCodes.InvalidRequest,
                    $"sourceMemoryId: '{sourceMemoryId}' is not a canonical UUID - pass the id exactly as returned by a previous memory call.",
                    nameof(sourceMemoryId)).NothingApplied()));
            }

            if (recordId is not null)
            {
                return Task.FromResult(ToolResults.Failure(new ToolError(
                    ToolErrorCodes.ParamConflict,
                    "sourceMemoryId promotes into a fresh record and cannot be combined with the id rewrite target " +
                    $"(got sourceMemoryId '{sourceMemoryId}' with id '{id}').",
                    nameof(sourceMemoryId)).NothingApplied()));
            }

            if (source is not null)
            {
                return Task.FromResult(ToolResults.Failure(new ToolError(
                    ToolErrorCodes.ParamConflict,
                    "the promote path stamps provenance memory://<id> itself; omit source when promoting " +
                    $"(got source '{source}' with sourceMemoryId '{sourceMemoryId}').",
                    nameof(source)).NothingApplied()));
            }

            promoteFrom = parsedMemory;
        }

        if (TomeParams.Validate(tome, nameof(tome)) is { } tomeError)
        {
            return Task.FromResult(ToolResults.Failure(tomeError.NothingApplied()));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var resolvedTome = await actors.ResolveTomeAsync(tome, ct);
            var actor = await actors.GetActorAsync(ct);
            var saved = promoteFrom is { } sourceId
                ? Promoted(await promotion.PromoteAsync(new KnowledgePromotionRequest
                {
                    SourceMemoryId = sourceId,
                    Domain = resolvedTome,
                    Title = title,
                    Body = body,
                    Tags = tags ?? [],
                    Confidence = confidence,
                    Actor = actor,
                }, ct))
                : SaveResult(await knowledge.SaveAsync(new KnowledgeRecordInput
                {
                    Id = recordId,
                    Domain = resolvedTome,
                    Title = title,
                    Body = body,
                    Tags = tags ?? [],
                    Source = source,
                    Confidence = confidence,
                    Actor = actor,
                }, ct));

            return ToolResults.Success(new KnowledgeUpsertView
            {
                Id = saved.Record.Id,
                Tome = saved.Record.Domain,
                Title = saved.Record.Title,
                Version = saved.Record.Version,
                Confidence = saved.Record.Confidence,
                Actor = saved.Record.Actor.ToString(),
                CreatedAt = saved.Record.CreatedAt,
                UpdatedAt = saved.Record.UpdatedAt,
                NearDuplicates = saved.NearMatches.Count == 0
                    ? null
                    : [.. saved.NearMatches.Select(match => new NearDuplicateView
                      {
                          MemoryId = match.MemoryId,
                          Similarity = match.Similarity,
                          Snippet = match.Snippet,
                      })],
            });
        }, cancellationToken);
    }

    private static (KnowledgeRecord Record, IReadOnlyList<NearMatch> NearMatches) SaveResult(KnowledgeRecord record) =>
        (record, []);

    private static (KnowledgeRecord Record, IReadOnlyList<NearMatch> NearMatches) Promoted(KnowledgePromotionResult result) =>
        (result.Record, result.NearMatches);
}
