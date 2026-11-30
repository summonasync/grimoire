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
        "Record a verdict on a knowledge record - a dumb door: stored with actor provenance, no scoring.";

    public Task<CallToolResult> Outcome(
        [Description("Guid of the record the verdict is about.")]
        string id,
        [Description("What happened when the fact was applied.")]
        [AllowedValues("Worked", "Failed", "Neutral")]
        string verdict,
        [Description("Optional context note.")]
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
