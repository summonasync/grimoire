using System.ComponentModel;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeLinkTool(IKnowledgeStore knowledge, MemoryActorProvider actors)
{
    public const string Name = "kn_link";

    public const string Title = "Link knowledge records";

    public const string Description =
        "Link two knowledge records with a typed relation; both endpoints must exist, re-linking the same pair and relation returns the existing edge.";

    public Task<CallToolResult> Link(
        [Description("Guid string of the source record.")]
        string fromId,
        [Description("Guid string of the target record.")]
        string toId,
        [Description("Relation label, e.g. supports, contradicts, refines.")]
        string relation,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(fromId, "D", out var from))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"fromId: '{fromId}' is not a canonical UUID - pass the id exactly as returned by a previous kn_ call.",
                nameof(fromId)).NothingApplied()));
        }

        if (!Guid.TryParseExact(toId, "D", out var to))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"toId: '{toId}' is not a canonical UUID - pass the id exactly as returned by a previous kn_ call.",
                nameof(toId)).NothingApplied()));
        }

        if (string.IsNullOrWhiteSpace(relation))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"relation: '{relation}' must not be empty or whitespace.",
                nameof(relation)).NothingApplied()));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var edge = await knowledge.LinkAsync(new KnowledgeEdgeInput
            {
                FromId = from,
                ToId = to,
                Relation = relation,
                Actor = await actors.GetActorAsync(ct),
            }, ct);
            return ToolResults.Success(KnowledgeViews.Edge(edge));
        }, cancellationToken);
    }
}
