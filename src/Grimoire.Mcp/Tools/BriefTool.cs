using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Grimoire.Core;
using Grimoire.Mcp.Projections;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tools;

internal sealed class BriefTool(BriefService brief, IMemoryStore store, MemoryActorProvider actors)
{
    public const string Name = "memory_brief";

    public const string Title = "Get the startup brief";

    public const string Description =
        "Load the session-start payload in one call: persona, top-scored facts, recent journal, the tombstone " +
        "digest, and the startup contract block in hint - read it here once instead of chaining persona_get, " +
        "recall and list. Sections fill in priority order under a char budget, journal bodies are capped per " +
        "entry and flagged truncated; the omission digest is capped too: BriefDigestMaxLinesPerSection (10) " +
        "per section inside a BriefDigestMaxTotalChars (2500) purse, Count true, Dropped the capped top - and " +
        "what no longer fits is named in omitted; state empty is cold start, not failure.";

    public Task<CallToolResult> Brief(
        [Description("Restrict to memories of one project.")]
        string? projectId = null,
        [Description("Restrict facts, journal and tombstones to these scopes; defaults to Project and Global, Session is never briefed.")]
        [AllowedValues("Session", "Project", "Global", "Personal")]
        string[]? scopes = null,
        [Description("Top facts per scope, default 5, clamped server-side.")]
        int? factsPerScope = null,
        [Description("Recent journal entries per scope, default 5, clamped server-side.")]
        int? journalPerScope = null,
        [Description("Tombstoned records in the digest, default 10, clamped server-side.")]
        int? tombstoneLimit = null,
        [Description("Tome to brief; omit for your resolved tome.")]
        string? tome = null,
        [Description("Add the daily section: the last working day's notes and today's, grouped by actor. Omit for the standard payload.")]
        bool? daily = null,
        CancellationToken cancellationToken = default)
    {
        var (scopesFilter, scopesError) = EnumParams.ParseEntries<MemoryScope>(scopes, nameof(scopes));
        if (scopesError is not null)
        {
            return Task.FromResult(ToolResults.Failure(scopesError));
        }

        if (TomeParams.Validate(tome, nameof(tome)) is { } tomeError)
        {
            return Task.FromResult(ToolResults.Failure(tomeError));
        }

        return ToolResults.ExecuteAsync(async ct =>
        {
            var resolvedTome = await actors.ResolveTomeAsync(tome, ct);
            var result = await brief.BriefAsync(new BriefQuery
            {
                Tome = resolvedTome,
                ProjectId = projectId,
                Scopes = scopesFilter ?? [],
                FactsPerScope = factsPerScope,
                JournalPerScope = journalPerScope,
                TombstoneLimit = tombstoneLimit,
                Daily = daily ?? false,
            }, ct);
            var tomeWarnings = await EmptyTomeWarning.BuildAsync(store, IsEmpty(result), tome, resolvedTome, ct);

            return ToolResults.Success(new BriefView
            {
                Tome = resolvedTome,
                Persona = ToPersonaSection(result, resolvedTome),
                Facts = ToItemsSection(result.FactsState, result.Facts, ToFactItem),
                Tombstones = ToItemsSection(result.TombstonesState, result.Tombstones, ToTombstoneItem),
                Journal = ToItemsSection(result.JournalState, result.Journal, ToJournalItem),
                Daily = daily == true ? ToDailySection(result) : null,
                Tomes = ToTomesSection(result),
                Policy = ToPolicySection(result),
                Omitted = [.. result.Omitted.Select(ToSectionName)],
                OmissionDigest = ToOmissionDigest(result.OmissionDigest),
                Hint = IsEmpty(result) ? $"{StartupContract} {EmptyTomeHint}" : StartupContract,
                CompactionDue = ToCompactionSection(result.CompactionDue),
                Warnings = WarningMerge.Merge(result.Warnings, tomeWarnings),
            });
        }, cancellationToken);
    }

    // The marker rides the section only when the backlog crossed the reflection threshold; a null
    // writes no key, so payloads under the threshold stay byte-identical to the pre-marker shape.
    private static BriefCompactionSection? ToCompactionSection(BriefCompactionDue? due) =>
        due is null
            ? null
            : new BriefCompactionSection
            {
                PendingEntries = due.PendingEntries,
                ReflectionDue = due.ReflectionDue ? true : null,
            };

    private const string PolicyNote =
        "applicable policy for this tome: knowledge records tagged 'policy', top by confidence then recency";

    // A tome with no policy records carries no policy key at all, so a payload that never held one
    // stays byte-identical; the note rides the section and explains its source to the reader.
    private static BriefPolicySection? ToPolicySection(BriefResult result) =>
        result.PolicyState is null
            ? null
            : new BriefPolicySection
            {
                Note = PolicyNote,
                State = result.PolicyState.Value,
                Items = [.. (result.PolicyItems ?? []).Select(ToPolicyItem)],
            };

    private static BriefPolicyItem ToPolicyItem(BriefPolicyEntry entry) => new()
    {
        MemoryId = entry.Id,
        Title = entry.Title,
        Body = entry.Body,
        Truncated = entry.Truncated,
        Confidence = entry.Confidence,
        WorkedCount = entry.WorkedCount,
        FailedCount = entry.FailedCount,
    };

    private static BriefDailySection ToDailySection(BriefResult result) => new()
    {
        State = result.DailyState,
        More = result.DailyMore,
        Groups = [.. result.DailyGroups.Select(group => new BriefDailyGroupItem
        {
            Day = group.Day,
            Bucket = group.Bucket,
            Actor = group.Actor,
            Entries = [.. group.Entries.Select(entry => new BriefDailyEntryItem
            {
                MemoryId = entry.Id,
                Content = entry.Content,
                Truncated = entry.Truncated,
                CreatedAt = entry.CreatedAt,
            })],
        })],
    };

    private const string EmptyTomeHint = "tome is empty — use memory_scry for cross-tome context";

    private const string StartupContract =
        "startup contract - how to work this server. At session start call memory_persona_get before writing " +
        "in the human's voice or making style calls - check, don't guess, and never invent empty persona " +
        "sections; run memory_recall before redoing work that may already have a decision on record. Write " +
        "with memory_remember when the human states a preference, decision or correction - record it as they " +
        "said it, not as your summary; kind Fact for statements that must still read true next week, Journal " +
        "for progress notes; scope Session dies with the session, Project needs projectId, Global is " +
        "cross-project truth, Personal is identity-level; the persona itself is human-curated, never write it " +
        "here. A near-duplicate write supersedes the older record and names the replaced id; retrying an " +
        "identical write replays it; maintenancePending=true means the record committed but duplicate cleanup " +
        "did not finish - replaying converges. Before you overwrite or retract a hit, walk memory_history so " +
        "the correction lands on the right generation; memory_forget keeps your reason on the tombstone for " +
        "the human to audit (inspect it via memory_list status=Tombstoned - nothing is hard-deleted, GC owns " +
        "that); memory_restore reverses a correction that turned out wrong. Compaction loop: when memory_stats " +
        "reports pendingCompaction or this reply carries compactionDue, pull memory_compact_candidates, write " +
        "one kind=Fact memory_remember per " +
        "cluster, then memory_forget each consumed entry with a reason like 'compacted into <new id>'; never " +
        "tombstone entries you did not actually distill. Conventions: reads accept tome= for another tome you " +
        "own, writes never cross tomes, memory_scry is the one cross-tome read; your tome is the Tome field " +
        "of this brief, and the tome keys scry accepts are the memory_stats.byTome keys. Routing: facts to " +
        "grimoire, live process state to the Overmind board; link a board entity with a tag shaped " +
        "overmind://entry/<uuid> - recall and list filter by tags. upstream_unavailable means the store or " +
        "embedding provider is unreachable - reads returned nothing, writes landed nothing, and the retry is " +
        "safe when infra is back.";

    // DailyState is Populated whenever the window found a note, whatever the daily purse did with it
    // afterwards — a note that never made it onto the wire is still a reason not to teach the scry door.
    private static bool IsEmpty(BriefResult result) =>
        result.PersonaState == BriefSectionState.Empty &&
        result.FactsState == BriefSectionState.Empty &&
        result.TombstonesState == BriefSectionState.Empty &&
        result.JournalState == BriefSectionState.Empty &&
        result.DailyState == BriefSectionState.Empty;

    private static BriefPersonaSection ToPersonaSection(BriefResult result, string tome)
    {
        return new BriefPersonaSection
        {
            State = result.PersonaState,
            Document = result.Persona is null
                ? null
                : new PersonaView
                {
                    Tome = tome,
                    Identity = result.Persona.Identity,
                    Tone = result.Persona.Tone,
                    Preferences = result.Persona.Preferences,
                    Rules = result.Persona.Rules,
                },
        };
    }

    private static BriefItemsSection<TOut> ToItemsSection<TIn, TOut>(
        BriefSectionState state,
        IReadOnlyList<TIn> items,
        Func<TIn, TOut> map)
        where TIn : class
    {
        return new BriefItemsSection<TOut>
        {
            State = state,
            Items = [.. items.Select(map)],
        };
    }

    private static BriefFactItem ToFactItem(BriefFact fact)
    {
        return new BriefFactItem
        {
            MemoryId = fact.Id,
            Content = fact.Content,
            Truncated = fact.Truncated,
            Scope = fact.Scope,
            Score = fact.Score,
            CreatedAt = fact.CreatedAt,
        };
    }

    private static BriefTombstoneItem ToTombstoneItem(BriefTombstone tombstone)
    {
        return new BriefTombstoneItem
        {
            MemoryId = tombstone.Id,
            Reason = tombstone.Reason,
            TombstonedAt = tombstone.TombstonedAt,
        };
    }

    private static BriefJournalItem ToJournalItem(BriefJournalEntry entry)
    {
        return new BriefJournalItem
        {
            MemoryId = entry.Id,
            Content = entry.Content,
            Truncated = entry.Truncated,
            Scope = entry.Scope,
            CreatedAt = entry.CreatedAt,
        };
    }

    private static BriefTomesSection? ToTomesSection(BriefResult result)
    {
        if (result.TomesState == BriefSectionState.Empty && result.TomesNote is null)
        {
            return null;
        }

        return new BriefTomesSection
        {
            State = result.TomesState,
            Items = [.. result.Tomes.Select(tome => new BriefTomeItem
            {
                Key = tome.Key,
                Description = tome.Description,
                CreatedBy = tome.CreatedBy,
            })],
            More = result.TomesMore,
            Note = result.TomesNote,
        };
    }

    // Core hands the digest over in its fixed section order (Facts, Tombstones, Journal, Daily) and that
    // order is the wire contract, so the projection walks the source and keeps the keys as they came:
    // a sorted or LINQ-grouped rebuild would quietly rearrange what the reader sees first. Nothing fell
    // out stays null, and null writes no key — an empty map would move the no-omission payload hash.
    private static IReadOnlyDictionary<string, BriefDigestSection>? ToOmissionDigest(
        IReadOnlyDictionary<BriefSection, BriefSectionOmissions>? digest)
    {
        if (digest is null)
        {
            return null;
        }

        var sections = new Dictionary<string, BriefDigestSection>(digest.Count, StringComparer.Ordinal);
        foreach (var (section, omissions) in digest)
        {
            sections[ToSectionName(section)] = new BriefDigestSection
            {
                Count = omissions.Count,
                Dropped = [.. omissions.Dropped.Select(ToOmittedItem)],
            };
        }

        return sections;
    }

    private static BriefOmittedItem ToOmittedItem(BriefOmittedRecord record) => new()
    {
        MemoryId = record.MemoryId,
        Excerpt = record.Excerpt,
        Reason = record.Reason,
        ExcerptCut = record.ExcerptCut,
    };

    private static string ToSectionName(BriefSection section) => section switch
    {
        BriefSection.Persona => "persona",
        BriefSection.Facts => "facts",
        BriefSection.Tombstones => "tombstones",
        BriefSection.Journal => "journal",
        BriefSection.Tomes => "tomes",
        BriefSection.Daily => "daily",
        BriefSection.Policy => "policy",
        _ => throw new ArgumentOutOfRangeException(nameof(section), section, "Unknown brief section."),
    };
}
