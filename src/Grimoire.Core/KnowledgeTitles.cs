namespace Grimoire.Core;

public static class KnowledgeTitles
{
    public const int MaxChars = 120;

    public static string Derive(string content)
    {
        var line = content.Split('\n').FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))?.Trim();
        line = string.IsNullOrEmpty(line) ? content.Trim() : line;

        return line.Length <= MaxChars ? line : line[..MaxChars];
    }
}
