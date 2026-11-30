using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeCommand(CliEnvironment environment)
{
    public Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        (invocation.Positional.FirstOrDefault() ?? "list") switch
        {
            "list" => new KnowledgeList(environment).RunAsync(invocation, services, cancellationToken),
            "get" => new KnowledgeGet(environment).RunAsync(invocation, services, cancellationToken),
            "top" => new KnowledgeTop(environment).RunAsync(invocation, services, cancellationToken),
            "search" => new KnowledgeSearch(environment).RunAsync(invocation, services, cancellationToken),
            "upsert" => new KnowledgeUpsert(environment).RunAsync(invocation, config, services, cancellationToken),
            "link" => new KnowledgeLink(environment).RunAsync(invocation, config, services, cancellationToken),
            "promote" => new KnowledgePromote(environment).RunAsync(invocation, config, services, cancellationToken),
            "export" => new KnowledgeExport(environment).RunAsync(invocation, services, cancellationToken),
            "import-facts" => new KnowledgeImportFacts(environment).RunAsync(invocation, config, services, cancellationToken),
            var action => throw new UsageException(
                $"Unknown knowledge action '{action}' (expected: list, get, top, search, upsert, link, promote, export, import-facts).",
                invocation.Spec),
        };
}
