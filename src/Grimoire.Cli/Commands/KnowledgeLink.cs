using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeLink(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        if (invocation.Positional.Count < 4)
        {
            throw new UsageException("Usage: grimoire knowledge link <from-id> <to-id> <relation>", spec);
        }

        var fromId = CliValues.KnowledgeId(spec, "from", invocation.Positional[1]);
        var toId = CliValues.KnowledgeId(spec, "to", invocation.Positional[2]);
        var relation = CliValues.RequiredText(spec, "The relation", invocation.Positional[3]);
        var identity = await KnowledgeInputs.IdentityAsync(environment, invocation, config, services, cancellationToken);
        var store = services.GetRequiredService<IKnowledgeStore>();

        try
        {
            var edge = await store.LinkAsync(new KnowledgeEdgeInput
            {
                FromId = fromId,
                ToId = toId,
                Relation = relation,
                Actor = identity.Actor,
            }, cancellationToken);

            environment.Output.WriteLine(
                $"Linked {fromId} -[{relation}]-> {toId} (edge {edge.Id})");
            return ExitCodes.Ok;
        }
        catch (KnowledgeDanglingReferenceException dangling)
        {
            throw new CommandException("not_found", dangling.Message, ExitCodes.NotFound);
        }
    }
}
