using System.Text.Json;
using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Grimoire.Cli.Commands;

internal sealed class KnowledgeExport(CliEnvironment environment)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
    };

    public async Task<int> RunAsync(
        CliInvocation invocation,
        IServiceProvider services,
        CancellationToken cancellationToken)
    {
        var store = services.GetRequiredService<IKnowledgeStore>();
        var query = KnowledgeInputs.Query(invocation, invocation.Spec);
        var path = invocation.Value("out");
        var exported = 0;

        if (path is null)
        {
            exported = await WriteAsync(environment.Output, store, query, cancellationToken);
            environment.Error.WriteLine($"Exported {exported} knowledge records as jsonl to stdout.");
            return ExitCodes.Ok;
        }

        var resolved = Path.GetFullPath(path, environment.WorkingDirectory);
        var directory = Path.GetDirectoryName(resolved);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using (var file = new StreamWriter(resolved))
        {
            exported = await WriteAsync(file, store, query, cancellationToken);
        }

        environment.Output.WriteLine($"Exported {exported} knowledge records to '{resolved}'");
        return ExitCodes.Ok;
    }

    private static async Task<int> WriteAsync(
        TextWriter writer,
        IKnowledgeStore store,
        KnowledgeListQuery query,
        CancellationToken cancellationToken)
    {
        var exported = 0;
        await foreach (var record in store.EnumerateAsync(query, cancellationToken))
        {
            await writer.WriteLineAsync(JsonSerializer.Serialize(Row(record), Json).AsMemory(), cancellationToken);
            exported++;
        }

        return exported;
    }

    private static KnowledgeExportRow Row(KnowledgeRecord record) => new()
    {
        Id = record.Id,
        Domain = record.Domain,
        Title = record.Title,
        Body = record.Body,
        Tags = record.Tags,
        Source = record.Source,
        Confidence = record.Confidence,
        Actor = new KnowledgeExportRow.MemoryActorShape(record.Actor.Alias, record.Actor.Vendor),
        CreatedAt = record.CreatedAt,
        UpdatedAt = record.UpdatedAt,
        Version = record.Version,
    };
}
