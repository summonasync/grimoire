using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeTopTool(IKnowledgeStore knowledge, MemoryActorProvider actors)
{
    public const string Name = "kn_top";

    public const string Title = "Top knowledge records";

    public const string Description =
        "Read the top knowledge records of one tome ranked by confidence, then recency - the bulk-fetch door for " +
        "standing facts; fuzzy semantic lookup belongs to memory_recall, exact text matching to kn_search.";

    public Task<CallToolResult> Top(
        [Description("Tome to read; omit for your resolved tome. The response echoes the tome actually read.")]
        string? tome = null,
        [Description("Maximum records to return, default 10.")]
        int limit = KnowledgeSearchQuery.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                "limit must be a positive integer.",
                nameof(limit))));
        }

        if (TomeParams.Validate(tome, nameof(tome)) is { } tomeError)
        {
            return Task.FromResult(ToolResults.Failure(tomeError));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var resolvedTome = await actors.ResolveTomeAsync(tome, ct);
            var records = await knowledge.TopAsync(new KnowledgeTopQuery { Domain = resolvedTome, Limit = limit }, ct);
            return ToolResults.Success(new KnowledgeTopView
            {
                Tome = resolvedTome,
                Records = [.. records.Select(KnowledgeViews.Record)],
                Count = records.Count,
            });
        }, cancellationToken);
    }
}
