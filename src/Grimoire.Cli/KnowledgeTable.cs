using Grimoire.Core;

namespace Grimoire.Cli;

internal static class KnowledgeTable
{
    public static void Write(TextWriter output, IReadOnlyList<KnowledgeRecord> records, IReadOnlyList<double>? scores = null)
    {
        var rows = records
            .Select((record, index) => scores is null
                ? Cells(record)
                : [scores[index].ToString("F3"), .. Cells(record)])
            .ToList();
        var header = scores is null ? Headers() : ["score", .. Headers()];
        var columns = header.Length;
        var widths = new int[columns];
        for (var column = 0; column < columns; column++)
        {
            widths[column] = Math.Max(header[column].Length, rows.Count == 0 ? 0 : rows.Max(row => row[column].Length));
        }

        output.WriteLine(Join(header, widths));
        foreach (var row in rows)
        {
            output.WriteLine(Join(row, widths));
        }
    }

    private static string[] Headers() => ["id", "tome", "v", "conf", "ok", "fail", "updated", "actor", "title"];

    private static string[] Cells(KnowledgeRecord record) =>
    [
        record.Id.ToString(),
        record.Domain,
        record.Version.ToString(),
        record.Confidence.ToString("F2"),
        record.WorkedCount.ToString(),
        record.FailedCount.ToString(),
        record.UpdatedAt.ToString("u"),
        record.Actor.ToString(),
        record.Title,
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
