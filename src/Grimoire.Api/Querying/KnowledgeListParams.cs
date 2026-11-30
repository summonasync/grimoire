namespace Grimoire.Api.Querying;

public sealed record KnowledgeListParams(
    string? Tome,
    string? Tag,
    string? Actor,
    int? Limit,
    string? Since,
    string? Until);
