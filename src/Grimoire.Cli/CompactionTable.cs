using Grimoire.Core;

namespace Grimoire.Cli;

internal static class CompactionTable
{
    public static void Write(TextWriter output, IReadOnlyList<CompactionCandidateGroup> groups)
    {
        var rows = groups.Select(Cells).ToList();
        var header = Headers();
        var widths = new int[header.Length];
        for (var column = 0; column < header.Length; column++)
        {
            widths[column] = Math.Max(header[column].Length, rows.Count == 0 ? 0 : rows.Max(row => row[column].Length));
        }

        output.WriteLine(Join(header, widths));
        foreach (var row in rows)
        {
            output.WriteLine(Join(row, widths));
        }
    }

    private static string[] Headers() => ["ids", "entries", "similarity", "stalest"];

    private static string[] Cells(CompactionCandidateGroup group) =>
    [
        string.Join(",", group.MemoryIds),
        group.MemoryIds.Count.ToString(),
        group.Similarity.ToString("F3"),
        group.StalestAccess.ToString("u"),
    ];

    private static string Join(string[] cells, int[] widths)
    {
        var parts = new string[cells.Length];
        for (var index = 0; index < cells.Length; index++)
        {
            parts[index] = index == cells.Length - 1 ? cells[index] : cells[index].PadRight(widths[index]);
        }

        return string.Join("  ", parts);
    }
}
