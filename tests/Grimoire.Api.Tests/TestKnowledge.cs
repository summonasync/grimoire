using Grimoire.Core;

namespace Grimoire.Api.Tests;

internal static class TestKnowledge
{
    public static readonly MemoryActor Agent = MemoryActor.Agent("gorefiend", "claude");

    public static KnowledgeRecord Seed(
        this GrimoireApiFactory factory,
        string title,
        string body,
        string domain = "dev",
        MemoryActor? actor = null,
        IReadOnlyList<string>? tags = null,
        string? source = null,
        double confidence = 0.5)
    {
        return factory.Knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = domain,
            Title = title,
            Body = body,
            Tags = tags ?? [],
            Source = source,
            Confidence = confidence,
            Actor = actor ?? Agent,
        }, CancellationToken.None).GetAwaiter().GetResult();
    }
}
