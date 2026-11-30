using System.Text.Json.Serialization;
using Grimoire.Core;

namespace Grimoire.Api.Contracts;

public sealed record PromoteKnowledgeResponse(KnowledgeRecord Record, string Tome)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<NearDuplicateResponse>? NearDuplicates { get; init; }
}
