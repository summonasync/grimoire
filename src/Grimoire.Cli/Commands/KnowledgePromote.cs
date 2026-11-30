using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgePromote(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        if (invocation.Positional.Count < 2)
        {
            throw new UsageException("Usage: grimoire knowledge promote <memory-id>", spec);
        }

        var sourceId = CliValues.KnowledgeId(spec, "id", invocation.Positional[1]);
        var memories = services.GetRequiredService<IMemoryStore>();
        var source = await memories.GetAsync(sourceId, cancellationToken)
            ?? throw new CommandException(
                "not_found",
                $"No memory record '{sourceId}' to promote. Look the id up with 'grimoire list' or 'grimoire recall'.",
                ExitCodes.NotFound);

        var identity = await KnowledgeInputs.IdentityAsync(environment, invocation, config, services, cancellationToken);
        var promotion = services.GetRequiredService<KnowledgePromotionService>();
        var result = await promotion.PromoteAsync(new KnowledgePromotionRequest
        {
            SourceMemoryId = sourceId,
            Domain = Domain(invocation, spec, source),
            Title = KnowledgeTitles.Derive(source.Content),
            Body = source.Content,
            Tags = CliValues.Tags(invocation.Value("tags")),
            Confidence = invocation.Value("confidence") is { } raw ? CliValues.Unit(spec, "confidence", raw) : 0.5,
            Actor = identity.Actor,
        }, cancellationToken);

        foreach (var match in result.NearMatches)
        {
            environment.Error.WriteLine(
                $"Warning: near-duplicate memory {match.MemoryId} (similarity {match.Similarity:F3}) already says: {match.Snippet}");
        }

        environment.Output.WriteLine(
            $"Promoted {sourceId} into knowledge {result.Record.Id} " +
            $"(tome '{result.Record.Domain}', v{result.Record.Version}, by {identity.Actor}); the memory stays Active.");
        return ExitCodes.Ok;
    }

    private static string Domain(CliInvocation invocation, CommandSpec spec, MemoryRecord source) =>
        CliValues.Tome(spec, invocation.Value("tome")) ?? source.Tome;
}
