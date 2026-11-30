using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeList(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var store = services.GetRequiredService<IKnowledgeStore>();
        var records = new List<KnowledgeRecord>();
        await foreach (var record in store.EnumerateAsync(KnowledgeInputs.Query(invocation, invocation.Spec), cancellationToken))
        {
            records.Add(record);
        }

        if (records.Count == 0)
        {
            environment.Output.WriteLine("No knowledge records.");
            return ExitCodes.Ok;
        }

        KnowledgeTable.Write(environment.Output, records);
        return ExitCodes.Ok;
    }
}
