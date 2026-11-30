using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeTop(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        if (invocation.Positional.Count < 2)
        {
            throw new UsageException("Usage: grimoire knowledge top <tome>", spec);
        }

        var tome = CliValues.Tome(spec, invocation.Positional[1])!;
        var limit = invocation.Value("limit") is { } raw ? CliValues.PositiveInt(spec, "limit", raw) : KnowledgeSearchQuery.DefaultLimit;

        var store = services.GetRequiredService<IKnowledgeStore>();
        var records = await store.TopAsync(new KnowledgeTopQuery { Domain = tome, Limit = limit }, cancellationToken);
        if (records.Count == 0)
        {
            environment.Output.WriteLine($"No knowledge records in tome '{tome}'.");
            return ExitCodes.Ok;
        }

        KnowledgeTable.Write(environment.Output, records);
        return ExitCodes.Ok;
    }
}
