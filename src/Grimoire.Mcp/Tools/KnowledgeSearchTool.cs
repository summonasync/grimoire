using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeSearchTool(IKnowledgeStore knowledge, MemoryActorProvider actors)
{
    public const string Name = "kn_search";

    public const string Title = "Search knowledge";

    public const string Description =
        "Full-text (FTS5) search over knowledge titles and bodies of one tome; hits carry no body - fetch it with kn_get.";

    public Task<CallToolResult> Search(
        [Description("Search text; terms are whitespace-split and prefix-matched, quotes are escaped, blank text matches nothing.")]
        string query,
        [Description("Tome to search; omit for your resolved tome. The response echoes the tome actually searched.")]
        string? tome = null,
        [Description("Maximum matches, default 10.")]
        int limit = KnowledgeSearchQuery.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                "query must not be empty or whitespace.",
                nameof(query))));
        }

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
            var matches = await knowledge.SearchAsync(
                new KnowledgeSearchQuery { Text = query, Domain = resolvedTome, Limit = limit },
                ct);
            return ToolResults.Success(new KnowledgeSearchView
            {
                Tome = resolvedTome,
                Matches = [.. matches.Select(KnowledgeViews.Hit)],
                Count = matches.Count,
            });
        }, cancellationToken);
    }
}
