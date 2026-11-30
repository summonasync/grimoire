using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class ReflectionCandidates(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var tome = ResolvedTome(invocation, services);
        var memories = services.GetRequiredService<MemoryService>();
        var knowledge = services.GetRequiredService<IKnowledgeStore>();

        var groups = await memories.GetCompactionCandidatesAsync(cancellationToken, tome);
        var flagged = (await knowledge.PolicyAsync(tome, cancellationToken))
            .Where(KnowledgeSupersedeRule.Flags)
            .ToList();

        environment.Output.WriteLine("journal clusters");
        if (groups.Count == 0)
        {
            environment.Output.WriteLine($"No stale journal clusters in tome '{tome}'.");
        }
        else
        {
            CompactionTable.Write(environment.Output, groups);
        }

        environment.Output.WriteLine();
        environment.Output.WriteLine("policy supersede candidates");
        if (flagged.Count == 0)
        {
            environment.Output.WriteLine($"No supersede candidates in tome '{tome}'.");
        }
        else
        {
            KnowledgeTable.Write(environment.Output, flagged);
        }

        return ExitCodes.Ok;
    }

    private static string ResolvedTome(CliInvocation invocation, IServiceProvider services) =>
        TomeKey.Normalize(
            CliValues.Tome(invocation.Spec, invocation.Value("tome"))
            ?? services.GetRequiredService<MemoryEngineOptions>().DefaultTome);
}
