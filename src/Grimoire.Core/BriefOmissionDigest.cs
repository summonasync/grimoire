using System.Text;

namespace Grimoire.Core;

internal static class BriefOmissionDigest
{
    // Each path re-sorts on the keys its own contract declares instead of trusting the order the
    // collect paths happened to enumerate: the upstream remainders lean on LINQ group-creation order,
    // which is an implementation behavior. Every digest test seeds an order that contradicts these
    // chains, so a regression to inherited enumeration goes red here.
    internal static IReadOnlyDictionary<BriefSection, BriefSectionOmissions>? Build(
        IReadOnlyList<BriefOmissionLine> facts,
        IReadOnlyList<BriefOmissionLine> tombstones,
        IReadOnlyList<BriefOmissionLine> journal,
        IReadOnlyList<BriefOmissionLine> daily,
        IReadOnlyList<BriefOmissionLine> policy,
        MemoryEngineOptions options)
    {
        // The Facts, Tombstones, Journal, Daily order is a wire contract; Policy appends after it and
        // never reshuffles the four.
        var sections = new (BriefSection Section, IReadOnlyList<BriefOmissionLine> Lines)[]
        {
            (BriefSection.Facts, SortFacts(facts)),
            (BriefSection.Tombstones, SortTombstones(tombstones)),
            (BriefSection.Journal, SortJournal(journal)),
            (BriefSection.Daily, SortDaily(daily)),
            (BriefSection.Policy, SortPolicy(policy)),
        };

        // The purse spends shaped excerpt chars in wire order and head-truncation rides the same sort
        // contract the chains above declare. A line that cannot fit counts as exhaustion, not a skip,
        // so a later section never leapfrogs the one the budget died in; Count stays the true total
        // and Dropped is a window, not the ledger.
        Dictionary<BriefSection, BriefSectionOmissions>? digest = null;
        var purse = Math.Max(0, options.BriefDigestMaxTotalChars);
        var perSection = Math.Max(0, options.BriefDigestMaxLinesPerSection);
        foreach (var (section, lines) in sections)
        {
            if (lines.Count == 0 || purse <= 0)
            {
                continue;
            }

            List<BriefOmittedRecord>? carried = null;
            for (var index = 0; index < lines.Count && index < perSection; index++)
            {
                var line = Shape(lines[index], options);
                if (line.Excerpt.Length > purse)
                {
                    purse = 0;
                    break;
                }

                carried ??= [];
                carried.Add(line);
                purse -= line.Excerpt.Length;
                if (purse <= 0)
                {
                    break;
                }
            }

            if (carried is null)
            {
                continue;
            }

            digest ??= [];
            digest[section] = new BriefSectionOmissions
            {
                Count = lines.Count,
                Dropped = carried,
            };
        }

        return digest;
    }

    private static IReadOnlyList<BriefOmissionLine> SortFacts(IReadOnlyList<BriefOmissionLine> lines) =>
        [.. lines
            .OrderBy(line => line.GroupRank)
            .ThenByDescending(line => line.Score)
            .ThenByDescending(line => line.Stamp)
            .ThenBy(line => line.Id)];

    private static IReadOnlyList<BriefOmissionLine> SortTombstones(IReadOnlyList<BriefOmissionLine> lines) =>
        [.. lines
            .OrderByDescending(line => line.Stamp)
            .ThenBy(line => line.Id)];

    private static IReadOnlyList<BriefOmissionLine> SortJournal(IReadOnlyList<BriefOmissionLine> lines) =>
        [.. lines
            .OrderBy(line => line.GroupRank)
            .ThenByDescending(line => line.Stamp)
            .ThenBy(line => line.Id)];

    private static IReadOnlyList<BriefOmissionLine> SortDaily(IReadOnlyList<BriefOmissionLine> lines) =>
        [.. lines
            .OrderBy(line => line.GroupRank)
            .ThenBy(line => line.Actor, StringComparer.OrdinalIgnoreCase)
            .ThenBy(line => line.Stamp)
            .ThenBy(line => line.Id)];

    private static IReadOnlyList<BriefOmissionLine> SortPolicy(IReadOnlyList<BriefOmissionLine> lines) =>
        [.. lines
            .OrderByDescending(line => line.Score)
            .ThenByDescending(line => line.Stamp)
            .ThenBy(line => line.Id)];

    private static BriefOmittedRecord Shape(BriefOmissionLine line, MemoryEngineOptions options)
    {
        var text = SingleLine(line.Text);
        if (text.Length <= Math.Max(0, options.BriefNeverTruncateChars))
        {
            return new BriefOmittedRecord
            {
                MemoryId = line.Id,
                Excerpt = text,
                Reason = line.Reason,
            };
        }

        var width = Math.Clamp(options.BriefDigestExcerptChars, 1, text.Length);
        return new BriefOmittedRecord
        {
            MemoryId = line.Id,
            Excerpt = text[..width],
            Reason = line.Reason,
            ExcerptCut = true,
        };
    }

    private static string SingleLine(string text)
    {
        if (!text.Any(char.IsWhiteSpace))
        {
            return text;
        }

        var folded = new StringBuilder(text.Length);
        var pending = false;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                pending = folded.Length > 0;
                continue;
            }

            if (pending)
            {
                folded.Append(' ');
                pending = false;
            }

            folded.Append(character);
        }

        return folded.ToString();
    }
}
