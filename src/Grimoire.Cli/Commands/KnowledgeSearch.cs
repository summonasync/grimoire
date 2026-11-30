using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeSearch(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        if (invocation.Positional.Count < 2)
        {
            throw new UsageException("Usage: grimoire knowledge search <query>", spec);
        }

        var text = string.Join(" ", invocation.Positional.Skip(1));
        var store = services.GetRequiredService<IKnowledgeStore>();
        var matches = await store.SearchAsync(new KnowledgeSearchQuery
        {
            Text = text,
            Domain = CliValues.Tome(spec, invocation.Value("tome")),
            Limit = invocation.Value("limit") is { } raw ? CliValues.PositiveInt(spec, "limit", raw) : KnowledgeSearchQuery.DefaultLimit,
        }, cancellationToken);

        if (matches.Count == 0)
        {
            environment.Output.WriteLine($"No knowledge matches '{text}'.");
            return ExitCodes.Ok;
        }

        KnowledgeTable.Write(
            environment.Output,
            [.. matches.Select(match => match.Record)],
            [.. matches.Select(match => match.Score)]);
        return ExitCodes.Ok;
    }
}
