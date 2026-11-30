using Grimoire.Core;

namespace Grimoire.Api.Contracts;

public sealed record KnowledgeListResponse(string? Tome, int Count, IReadOnlyList<KnowledgeRecord> Items);
