using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeGet(CliEnvironment environment)
{
    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var spec = invocation.Spec;
        if (invocation.Positional.Count < 2)
        {
            throw new UsageException("Usage: grimoire knowledge get <id>", spec);
        }

        var id = CliValues.KnowledgeId(spec, "id", invocation.Positional[1]);
        var store = services.GetRequiredService<IKnowledgeStore>();
        var record = await store.GetAsync(id, cancellationToken)
            ?? throw new CommandException("not_found", $"No knowledge record '{id}'.", ExitCodes.NotFound);

        var output = environment.Output;
        output.WriteLine(
            $"{record.Id} ({record.Domain}, v{record.Version}, confidence {record.Confidence.ToString("F2")})");
        output.WriteLine(record.Title);
        IndentLines(output, record.Body);
        output.WriteLine(record.Tags.Count == 0 ? "tags: (none)" : $"tags: {string.Join(",", record.Tags)}");
        output.WriteLine($"source: {record.Source ?? "(none)"}");
        output.WriteLine(
            $"written by {record.Actor}, created {record.CreatedAt:u}, updated {record.UpdatedAt:u}");

        await VersionsAsync(output, store, record, cancellationToken);
        await EdgesAsync(output, store, record, cancellationToken);
        await OutcomesAsync(output, store, record, cancellationToken);
        return ExitCodes.Ok;
    }

    private static async Task VersionsAsync(
        TextWriter output,
        IKnowledgeStore store,
        KnowledgeRecord record,
        CancellationToken cancellationToken)
    {
        var versions = await store.GetVersionsAsync(record.Id, cancellationToken);
        output.WriteLine("versions:");
        if (versions.Count == 0)
        {
            output.WriteLine("  (none)");
            return;
        }

        foreach (var version in versions)
        {
            output.WriteLine($"  v{version.Version} {version.SavedAt:u} by {version.Actor}");
            output.WriteLine($"    {version.Title}");
        }
    }

    private static async Task EdgesAsync(
        TextWriter output,
        IKnowledgeStore store,
        KnowledgeRecord record,
        CancellationToken cancellationToken)
    {
        var edges = await store.GetEdgesAsync(record.Id, cancellationToken);
        output.WriteLine("edges:");
        if (edges.Count == 0)
        {
            output.WriteLine("  (none)");
            return;
        }

        foreach (var edge in edges)
        {
            var arrow = edge.FromId == record.Id ? $"->{edge.ToId}" : $"<-{edge.FromId}";
            output.WriteLine($"  {arrow} [{edge.Relation}] ({edge.Id})");
        }
    }

    private static async Task OutcomesAsync(
        TextWriter output,
        IKnowledgeStore store,
        KnowledgeRecord record,
        CancellationToken cancellationToken)
    {
        var outcomes = await store.GetOutcomesAsync(record.Id, cancellationToken);
        output.WriteLine("outcomes:");
        if (record.LastOutcomeAt is { } last)
        {
            output.WriteLine($"  worked: {record.WorkedCount} failed: {record.FailedCount} last: {last:u}");
        }

        if (outcomes.Count == 0)
        {
            output.WriteLine("  (none)");
            return;
        }

        foreach (var outcome in outcomes)
        {
            var note = outcome.Note is null ? string.Empty : $": {outcome.Note}";
            output.WriteLine($"  {outcome.Verdict} {outcome.CreatedAt:u} by {outcome.Actor}{note}");
        }
    }

    private static void IndentLines(TextWriter output, string body)
    {
        foreach (var line in body.Split('\n'))
        {
            output.WriteLine($"  {line.TrimEnd('\r')}");
        }
    }
}
