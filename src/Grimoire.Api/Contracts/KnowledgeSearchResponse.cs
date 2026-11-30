using Grimoire.Core;

namespace Grimoire.Api.Contracts;

public sealed record KnowledgeSearchResponse(string Query, string? Tome, int Count, IReadOnlyList<KnowledgeMatch> Matches);
