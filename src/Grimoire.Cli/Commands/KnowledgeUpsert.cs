using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeUpsert(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        var body = invocation.Positional.Count > 1
            ? string.Join(" ", invocation.Positional.Skip(1))
            : throw new UsageException("Usage: grimoire knowledge upsert <body> --title <text>", spec);
        var title = invocation.Value("title")
            ?? throw new UsageException(
                "knowledge upsert needs --title <text>; the body comes as the positional argument.", spec);
        CliValues.RequiredText(spec, "--title", title);

        var identity = await KnowledgeInputs.IdentityAsync(environment, invocation, config, services, cancellationToken);
        var confidence = invocation.Value("confidence") is { } raw ? CliValues.Unit(spec, "confidence", raw) : 0.5;
        var recordId = invocation.Value("id") is { } rawId ? (Guid?)CliValues.KnowledgeId(spec, "id", rawId) : null;

        var store = services.GetRequiredService<IKnowledgeStore>();
        var record = await store.SaveAsync(new KnowledgeRecordInput
        {
            Id = recordId,
            Domain = identity.Tome,
            Title = title,
            Body = body,
            Tags = CliValues.Tags(invocation.Value("tags")),
            Source = invocation.Value("source"),
            Confidence = confidence,
            Actor = identity.Actor,
        }, cancellationToken);

        environment.Output.WriteLine(
            $"Upserted {record.Id} (tome '{record.Domain}', v{record.Version}, by {identity.Actor})");
        return ExitCodes.Ok;
    }
}
