using Grimoire.Api.Tomes;
using Grimoire.Core;

namespace Grimoire.Api.Querying;

public static class KnowledgeQueryParser
{
    public const int DefaultLimit = 100;

    public const int MaxLimit = 500;

    public static KnowledgeListQuery ParseList(KnowledgeListParams query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var range = ParseRange(query.Since, query.Until);

        return new KnowledgeListQuery
        {
            Domain = ParseTome(query.Tome, "tome"),
            Tags = SplitList(query.Tag),
            Actor = query.Actor,
            CreatedAfter = range.Since,
            CreatedBefore = range.Until,
            Limit = ParseLimit(query.Limit),
        };
    }

    public static KnowledgeSearchQuery ParseSearch(string? text, string? tome, int? limit)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new KnowledgeQueryException("invalid_query", "A search query is required; pass it as the 'q' parameter.");
        }

        return new KnowledgeSearchQuery
        {
            Text = text,
            Domain = ParseTome(tome, "tome"),
            Limit = ParseLimit(limit),
        };
    }

    public static KnowledgeTopQuery ParseTop(string? tome, int? limit) => new()
    {
        Domain = ParseTome(tome, "tome") ?? throw new KnowledgeQueryException(
            "invalid_tome",
            TomeParam.InvalidMessage("tome", null)),
        Limit = ParseLimit(limit),
    };

    private static string? ParseTome(string? raw, string paramName)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (!TomeKey.TryNormalize(raw, out var tome))
        {
            throw new KnowledgeQueryException("invalid_tome", TomeParam.InvalidMessage(paramName, raw));
        }

        return tome;
    }

    private static int ParseLimit(int? raw)
    {
        if (raw is null)
        {
            return DefaultLimit;
        }

        if (raw is < 1 or > MaxLimit)
        {
            throw new KnowledgeQueryException(
                "invalid_limit",
                $"limit must be between 1 and {MaxLimit} but was '{raw}'.");
        }

        return raw.Value;
    }

    private static CreatedAtRange ParseRange(string? since, string? until)
    {
        try
        {
            return CreatedAtRange.Parse(since, until);
        }
        catch (ArgumentException failure)
        {
            throw new KnowledgeQueryException($"invalid_{failure.ParamName}", failure.Message);
        }
    }

    private static string[] SplitList(string? raw) => string.IsNullOrWhiteSpace(raw)
        ? []
        : raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
