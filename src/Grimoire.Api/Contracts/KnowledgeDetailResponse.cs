using Grimoire.Core;

namespace Grimoire.Api.Contracts;

public sealed record KnowledgeDetailResponse(
    KnowledgeRecord Record,
    IReadOnlyList<KnowledgeRecordVersion> Versions,
    IReadOnlyList<KnowledgeEdge> Edges,
    IReadOnlyList<KnowledgeOutcome> Outcomes);
