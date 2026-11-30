using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeImportFacts(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        GrimoireOptions config,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var identity = await KnowledgeInputs.IdentityAsync(environment, invocation, config, services, cancellationToken);
        var importer = services.GetRequiredService<KnowledgeFactImporter>();
        var result = await importer.ImportAsync(new KnowledgeImportRequest
        {
            Actor = identity.Actor,
            Tome = CliValues.Tome(invocation.Spec, invocation.Value("tome")),
            Apply = CliValues.Switch(invocation, invocation.Spec, "apply"),
        }, cancellationToken);

        var output = environment.Output;
        if (!result.Applied)
        {
            foreach (var candidate in result.Candidates)
            {
                output.WriteLine(
                    $"  {candidate.MemoryId} {candidate.Tome} would import '{candidate.Title}' " +
                    $"({candidate.BodyChars} chars, {candidate.Provenance})");
            }
        }

        foreach (var failure in result.Failures)
        {
            output.WriteLine($"  FAILED {failure.MemoryId}: {failure.Message}");
        }

        var counts = result.Counts;
        output.WriteLine(
            $"{counts.Considered} facts considered: {counts.Imported} imported, " +
            $"{counts.Skipped} skipped (already imported), {counts.Errors} errors" +
            (string.IsNullOrWhiteSpace(invocation.Value("tome")) ? "" : $" in tome '{invocation.Value("tome")}'") + ".");
        if (!result.Applied)
        {
            output.WriteLine("Dry run only; rerun with --apply to import these facts.");
        }

        return result.Applied && counts.Errors > 0 ? ExitCodes.Runtime : ExitCodes.Ok;
    }
}
