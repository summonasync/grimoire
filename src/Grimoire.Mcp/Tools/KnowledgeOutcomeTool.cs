using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class KnowledgeOutcomeTool(IKnowledgeStore knowledge, MemoryActorProvider actors)
{
    public const string Name = "kn_outcome";

    public const string Title = "Record a knowledge verdict";

    public const string Description =
        "Record a verdict on a knowledge record - a dumb door: the verdict is stored with your actor provenance and no scoring runs here.";

    public Task<CallToolResult> Outcome(
        [Description("Guid string of the record the verdict is about.")]
        string id,
        [Description("What happened when the fact was applied; case-sensitive.")]
        [AllowedValues("Worked", "Failed", "Neutral")]
        string verdict,
        [Description("Optional note with context, e.g. where the fact was applied.")]
        string? note = null,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(id, "D", out var recordId))
        {
            return Task.FromResult(ToolResults.Failure(new ToolError(
                ToolErrorCodes.InvalidRequest,
                $"id: '{id}' is not a canonical UUID - pass the id exactly as returned by a previous kn_ call.",
                nameof(id)).NothingApplied()));
        }

        var (verdictValue, verdictError) = EnumParams.ParseRequired<KnowledgeVerdict>(verdict, nameof(verdict));
        if (verdictError is not null)
        {
            return Task.FromResult(ToolResults.Failure(verdictError.NothingApplied()));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var outcome = await knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
            {
                RecordId = recordId,
                Verdict = verdictValue.ToString(),
                Note = note,
                Actor = await actors.GetActorAsync(ct),
            }, ct);
            return ToolResults.Success(KnowledgeViews.Outcome(outcome));
        }, cancellationToken);
    }
}
