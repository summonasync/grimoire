namespace Grimoire.Infrastructure.Knowledge;

internal static class FtsMatchBuilder
{
    public static string? Build(string text)
    {
        var terms = text.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (terms.Length is 0)
        {
            return null;
        }

        return string.Join(' ', terms.Select(term => $"\"{term.Replace("\"", "\"\"")}\"*"));
    }
}
