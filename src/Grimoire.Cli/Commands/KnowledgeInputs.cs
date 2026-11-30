using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal static class KnowledgeInputs
{
    public static KnowledgeListQuery Query(CliInvocation invocation, CommandSpec spec)
    {
        var range = Window(invocation, spec);
        return new KnowledgeListQuery
        {
            Domain = CliValues.Tome(spec, invocation.Value("tome")),
            Tags = CliValues.Tags(invocation.Value("tag")),
            Actor = invocation.Value("actor"),
            CreatedAfter = range.Since,
            CreatedBefore = range.Until,
            Limit = invocation.Value("limit") is { } raw ? CliValues.PositiveInt(spec, "limit", raw) : null,
        };
    }

    public static Task<CliIdentity> IdentityAsync(
        CliEnvironment environment,
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        ActorResolver.ResolveAsync(
            environment,
            invocation.Value("actor"),
            invocation.Value("tome"),
            config.DefaultTome,
            services.GetRequiredService<IActorClaimProvider>(),
            services.GetService<IAgentIdentitySource>(),
            cancellationToken);

    private static CreatedAtRange Window(CliInvocation invocation, CommandSpec spec)
    {
        try
        {
            return CreatedAtRange.Parse(invocation.Value("since"), invocation.Value("until"));
        }
        catch (ArgumentException ex) when (ex.ParamName is "since" or "until")
        {
            throw new UsageException(ex.Message, spec);
        }
    }
}
