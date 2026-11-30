using Grimoire.Cli.CommandLine;
using Grimoire.Core;
using Grimoire.Mcp;

namespace Grimoire.Cli;

internal static class CliValues
{
    public static MemoryScope Scope(CommandSpec spec, string? value, MemoryScope fallback) =>
        value is null ? fallback : ParseScope(spec, value);

    public static IReadOnlyList<MemoryScope> ScopeList(CommandSpec spec, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var scopes = new List<MemoryScope>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            scopes.Add(ParseScope(spec, part));
        }

        return scopes;
    }

    public static MemoryKind Kind(CommandSpec spec, string? value, MemoryKind fallback) =>
        value is null ? fallback
            : Enum.TryParse<MemoryKind>(value, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind
            : throw new UsageException($"Unknown kind '{value}' (expected: journal, fact).", spec);

    public static MemoryStatus Status(CommandSpec spec, string? value, MemoryStatus fallback) =>
        value is null ? fallback
            : Enum.TryParse<MemoryStatus>(value, ignoreCase: true, out var status) && Enum.IsDefined(status) ? status
            : throw new UsageException($"Unknown status '{value}' (expected: active, superseded, tombstoned).", spec);

    public static PersonaSection Section(CommandSpec spec, string value) =>
        Enum.TryParse<PersonaSection>(value, ignoreCase: true, out var section) && Enum.IsDefined(section) ? section
            : throw new UsageException(
                $"Unknown persona section '{value}' (expected: identity, tone, preferences, rules).", spec);

    public static IReadOnlyList<string> Tags(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static double Unit(CommandSpec spec, string name, string value)
    {
        if (NumericGrammar.Classify(value, out var number) != NumberVerdict.Finite || number < 0 || number > 1)
        {
            throw new UsageException($"--{name} must be a number between 0 and 1, got '{value}'.", spec);
        }

        return number;
    }

    public static double Hours(CommandSpec spec, string name, string value)
    {
        if (NumericGrammar.Classify(value, out var hours) != NumberVerdict.Finite || hours <= 0)
        {
            throw new UsageException($"--{name} must be a positive number of hours, got '{value}'.", spec);
        }

        return hours;
    }

    public static int PositiveInt(CommandSpec spec, string name, string value)
    {
        if (!NumericGrammar.TryWholeNumber(value, out var number) || number <= 0)
        {
            throw new UsageException($"--{name} must be a positive integer, got '{value}'.", spec);
        }

        return number;
    }

    public static bool Switch(CliInvocation invocation, CommandSpec spec, string name) =>
        invocation.Value(name) is { } value
            ? bool.TryParse(value, out var flag) ? flag
                : throw new UsageException($"--{name} expects true or false, got '{value}'.", spec)
            : false;

    public static BriefFormat Format(CommandSpec spec, string? value) =>
        value is null ? BriefFormat.Text
            : Enum.TryParse<BriefFormat>(value, ignoreCase: true, out var format) && Enum.IsDefined(format) ? format
            : throw new UsageException($"Unknown format '{value}' (expected: text, hook).", spec);

    public static ScryAttribution Attribution(CommandSpec spec, string? value) =>
        value is null ? ScryAttribution.None
            : Enum.TryParse<ScryAttribution>(value, ignoreCase: true, out var attribution) && Enum.IsDefined(attribution)
                ? attribution
                : throw new UsageException(
                    $"Unknown attribution '{value}' (expected: none, light, full).", spec);

    public static IReadOnlyList<string> TomeList(CommandSpec spec, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var tomes = new List<string>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TomeKey.TryNormalize(part, out var tome))
            {
                throw new UsageException(
                    $"Each entry of --tomes must be a lowercase kebab-case tome key; '{part}' is not a valid tome key.", spec);
            }

            tomes.Add(tome);
        }

        return tomes;
    }

    private static MemoryScope ParseScope(CommandSpec spec, string value) =>
        Enum.TryParse<MemoryScope>(value, ignoreCase: true, out var scope) && Enum.IsDefined(scope) ? scope
            : throw new UsageException($"Unknown scope '{value}' (expected: session, project, global, personal).", spec);

    internal static string? Tome(CommandSpec spec, string? value) =>
        value is null
            ? null
            : TomeKey.TryNormalize(value, out var tome)
                ? tome
                : throw new UsageException(
                    $"--tome must be a lowercase kebab-case tome key; '{value}' is not a valid tome key.", spec);

    internal static Guid KnowledgeId(CommandSpec spec, string name, string value) =>
        Guid.TryParseExact(value, "D", out var id)
            ? id
            : throw new UsageException(
                $"--{name}: '{value}' is not a canonical UUID - pass the id exactly as a knowledge verb returned it.", spec);

    internal static string RequiredText(CommandSpec spec, string what, string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new UsageException($"{what} must not be empty or whitespace.", spec)
            : value;
}
