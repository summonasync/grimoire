using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class ReflectionCommand(CliEnvironment environment)
{
    public Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        (invocation.Positional.FirstOrDefault() ?? "candidates") switch
        {
            "candidates" => new ReflectionCandidates(environment).RunAsync(invocation, services, cancellationToken),
            var action => throw new UsageException(
                $"Unknown reflection action '{action}' (expected: candidates).",
                invocation.Spec),
        };
}
