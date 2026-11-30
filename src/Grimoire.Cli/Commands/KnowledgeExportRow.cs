namespace Grimoire.Cli.Commands;

internal sealed record KnowledgeExportRow
{
    public required Guid Id { get; init; }

    public required string Domain { get; init; }

    public required string Title { get; init; }

    public required string Body { get; init; }

    public required IReadOnlyList<string> Tags { get; init; }

    public string? Source { get; init; }

    public required double Confidence { get; init; }

    public required MemoryActorShape Actor { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    public required int Version { get; init; }

    internal sealed record MemoryActorShape(string Alias, string? Vendor);
}
