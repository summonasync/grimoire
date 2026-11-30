namespace Grimoire.Core;

public sealed class KnowledgePromotionService(
    IMemoryStore memories,
    IKnowledgeStore knowledge,
    IEmbeddingProvider embeddings,
    MemoryEngineOptions? options = null)
{
    private const int ProbeLimit = 5;

    private const int NearMatchLimit = 3;

    private const int NearSnippetChars = 160;

    private readonly MemoryEngineOptions _options = options ?? new();

    public async Task<KnowledgePromotionResult> PromoteAsync(KnowledgePromotionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = await memories.GetAsync(request.SourceMemoryId, cancellationToken)
            ?? throw new KnowledgeSourceMemoryNotFoundException(request.SourceMemoryId);

        var vector = await embeddings.EmbedAsync($"{request.Title}\n{request.Body}", cancellationToken);
        var matches = await memories.SearchAsync(vector, ProbeFilter(request.Domain), ProbeLimit, cancellationToken);

        var record = await knowledge.SaveAsync(new KnowledgeRecordInput
        {
            Domain = request.Domain,
            Title = request.Title,
            Body = request.Body,
            Tags = request.Tags,
            Source = KnowledgeProvenance.ForMemory(source.Id),
            Confidence = request.Confidence,
            Actor = request.Actor,
        }, cancellationToken);

        return new KnowledgePromotionResult { Record = record, NearMatches = SelectNearMatches(matches, source.Id) };
    }

    private MemoryFilter ProbeFilter(string domain) => new()
    {
        Status = MemoryStatus.Active,
        Tome = domain,
        ExcludeTags = [PersonaSectionExtensions.PersonaTag],
    };

    private IReadOnlyList<NearMatch> SelectNearMatches(IReadOnlyList<VectorMatch> matches, Guid sourceId) => [.. matches
        .Where(match => match.Similarity >= _options.NearDuplicateSimilarityThreshold)
        .Where(match => match.Record.Id != sourceId)
        .OrderByDescending(match => match.Similarity)
        .ThenBy(match => match.Record.Id)
        .Take(NearMatchLimit)
        .Select(match => new NearMatch
        {
            MemoryId = match.Record.Id,
            Similarity = match.Similarity,
            Snippet = Snippet(match.Record.Content),
        })];

    private static string Snippet(string content)
    {
        var line = content.Split('\n')[0].TrimEnd('\r');

        return line.Length <= NearSnippetChars ? line : line[..NearSnippetChars];
    }
}
