using Grimoire.Core;

namespace Grimoire.Api.Contracts;

public sealed record KnowledgeTopResponse(string Tome, int Count, IReadOnlyList<KnowledgeRecord> Items);
