namespace Grimoire.Core;

public static class StableCurrentDirectory
{
    private static readonly string? Snapshot = Read();

    public static string? Resolve() => Read() ?? Snapshot;

    private static string? Read()
    {
        try
        {
            return Environment.CurrentDirectory;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
