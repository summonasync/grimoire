namespace Grimoire.Core;

public sealed class KnowledgeFactImporter(IMemoryStore memories, KnowledgePromotionService promotion, IKnowledgeStore knowledge)
{
    private const int TitleChars = 120;

    public async Task<KnowledgeImportResult> ImportAsync(KnowledgeImportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var facts = await memories.ListAsync(FactFilter(request.Tome), cancellationToken);
        var ordered = facts.OrderBy(record => record.CreatedAt).ThenBy(record => record.Id).ToArray();

        var candidates = new List<KnowledgeImportCandidate>();
        var failures = new List<KnowledgeImportFailure>();
        var imported = 0;
        var skipped = 0;

        foreach (var fact in ordered)
        {
            var provenance = KnowledgeProvenance.ForMemory(fact.Id);
            if (await knowledge.FindBySourceAsync(provenance, cancellationToken) is not null)
            {
                skipped++;
                continue;
            }

            candidates.Add(Candidate(fact, provenance));
            if (!request.Apply)
            {
                continue;
            }

            try
            {
                await promotion.PromoteAsync(Contract(fact, request.Actor), cancellationToken);
                imported++;
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                failures.Add(new KnowledgeImportFailure { MemoryId = fact.Id, Message = FirstLine(failure.Message) });
            }
        }

        return new KnowledgeImportResult
        {
            Applied = request.Apply,
            Counts = new KnowledgeImportCounts
            {
                Considered = ordered.Length,
                Imported = imported,
                Skipped = skipped,
                Errors = failures.Count,
            },
            Candidates = candidates,
            Failures = failures,
        };
    }

    private static MemoryFilter FactFilter(string? tome) => new()
    {
        Kind = MemoryKind.Fact,
        Status = MemoryStatus.Active,
        Tome = tome,
        ExcludeTags = [PersonaSectionExtensions.PersonaTag],
    };

    private static KnowledgePromotionRequest Contract(MemoryRecord fact, MemoryActor actor) => new()
    {
        SourceMemoryId = fact.Id,
        Domain = fact.Tome,
        Title = DeriveTitle(fact.Content),
        Body = fact.Content,
        Tags = fact.Tags,
        Confidence = fact.Importance,
        Actor = actor,
    };

    private static KnowledgeImportCandidate Candidate(MemoryRecord fact, string provenance) => new()
    {
        MemoryId = fact.Id,
        Tome = fact.Tome,
        Title = DeriveTitle(fact.Content),
        BodyChars = fact.Content.Length,
        Provenance = provenance,
    };

    private static string DeriveTitle(string content)
    {
        var line = content.Split('\n').FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))?.Trim();
        line = string.IsNullOrEmpty(line) ? content.Trim() : line;

        return line.Length <= TitleChars ? line : line[..TitleChars];
    }

    private static string FirstLine(string message)
    {
        var line = message.Split('\n')[0].TrimEnd('\r');

        return string.IsNullOrWhiteSpace(line) ? "No diagnostics were provided." : line;
    }
}
