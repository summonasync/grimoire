namespace Grimoire.Api.Querying;

public sealed class KnowledgeQueryException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
