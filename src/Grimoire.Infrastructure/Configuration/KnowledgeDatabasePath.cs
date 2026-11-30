namespace Grimoire.Infrastructure.Configuration;

public static class KnowledgeDatabasePath
{
    public const string FileName = "knowledge.db";

    public static string Resolve(string? configured, string? configPath)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        var baseDirectory = string.IsNullOrWhiteSpace(configPath) ? ConfigLoader.DefaultPath : configPath;
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseDirectory))
            ?? Path.GetDirectoryName(ConfigLoader.DefaultPath)!;
        return Path.Combine(directory, FileName);
    }
}
