using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeGetTool(IKnowledgeStore knowledge)
{
    public const string Name = "kn_get";

    public const string Title = "Fetch a knowledge record";

    public const string Description =
        "Fetch one knowledge record with its body, full version history, edges and outcomes - the drill-in read for anything a kn_search or kn_top hit surfaces.";

    public Task<CallToolResult> Get(
        [Description("Guid string of the record, exactly as a previous kn_ call returned it.")]
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(id, "D", out var recordId))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"id: '{id}' is not a canonical UUID - pass the id exactly as returned by a previous kn_ call.",
                nameof(id))));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var record = await knowledge.GetAsync(recordId, ct)
                ?? throw new KnowledgeRecordNotFoundException(recordId);
            return ToolResults.Success(new KnowledgeGetView
            {
                Record = KnowledgeViews.Full(record),
                Versions = [.. (await knowledge.GetVersionsAsync(recordId, ct)).Select(KnowledgeViews.Version)],
                Edges = [.. (await knowledge.GetEdgesAsync(recordId, ct)).Select(KnowledgeViews.Edge)],
                Outcomes = [.. (await knowledge.GetOutcomesAsync(recordId, ct)).Select(KnowledgeViews.Outcome)],
            });
        }, cancellationToken);
    }
}
