using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeUpsertTool(IKnowledgeStore knowledge, MemoryActorProvider actors)
{
    public const string Name = "kn_upsert";

    public const string Title = "Create or rewrite a knowledge record";

    public const string Description =
        "Create or rewrite a knowledge record - the canon store for standing facts; a rewrite bumps the version and keeps the old one readable. " +
        "nearDuplicates is reserved for the promote-path near-duplicate check (absent today).";

    public Task<CallToolResult> Upsert(
        [Description("Short title of the fact.")]
        string title,
        [Description("The fact itself, self-contained and understandable without this conversation.")]
        string body,
        [Description("Tome namespace to store in; omit for your resolved tome; the response echoes where it landed.")]
        string? tome = null,
        [Description("Optional free-form tags.")]
        string[]? tags = null,
        [Description("Optional provenance of the fact, e.g. memory://<id> when promoted from agent memory.")]
        string? source = null,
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

        if (TomeParams.Validate(tome, nameof(tome)) is { } tomeError)
        {
            return Task.FromResult(ToolResults.Failure(tomeError.NothingApplied()));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var resolvedTome = await actors.ResolveTomeAsync(tome, ct);
            var saved = await knowledge.SaveAsync(new KnowledgeRecordInput
            {
                Id = recordId,
                Domain = resolvedTome,
                Title = title,
                Body = body,
                Tags = tags ?? [],
                Source = source,
                Confidence = confidence,
                Actor = await actors.GetActorAsync(ct),
            }, ct);

            return ToolResults.Success(new KnowledgeUpsertView
            {
                Id = saved.Id,
                Tome = saved.Domain,
                Title = saved.Title,
                Version = saved.Version,
                Confidence = saved.Confidence,
                Actor = saved.Actor.ToString(),
                CreatedAt = saved.CreatedAt,
                UpdatedAt = saved.UpdatedAt,
                NearDuplicates = null,
            });
        }, cancellationToken);
    }
}
