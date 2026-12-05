using Qdrant.Client.Grpc;

namespace Grimoire.Infrastructure.Memory;

public readonly record struct EmbeddingFingerprint(string Provider, string Model, int Dimensions)
{
    public static readonly Guid MarkerPointId = Guid.Parse("7a1c9f3e-5b2d-4c8e-9f60-3d8a1b5c7e92");

    public const string ProviderField = "__grimoire_embedding_provider";

    public const string ModelField = "__grimoire_embedding_model";

    public const string DimensionsField = "__grimoire_embedding_dimensions";

    public const string ReindexStateField = "__grimoire_reindex_state";

    public const string ReindexStateInProgress = "in_progress";

    // Stores, markers and exports written before the provider field existed all came from Ollama.
    public const string LegacyProvider = "ollama";

    public static EmbeddingFingerprint From(string provider, string model, int dimensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dimensions);

        return new EmbeddingFingerprint(provider.Trim().ToLowerInvariant(), model, dimensions);
    }

    public string Label =>
        Provider == LegacyProvider ? Model : $"{Provider}/{Model}";

    public IReadOnlyDictionary<string, Value> ToPayload() => new Dictionary<string, Value>
    {
        [ProviderField] = Provider,
        [ModelField] = Model,
        [DimensionsField] = Dimensions,
    };

    public static EmbeddingFingerprint? FromPayload(IReadOnlyDictionary<string, Value> payload)
    {
        if (!payload.TryGetValue(ModelField, out var model) || !payload.TryGetValue(DimensionsField, out var dimensions))
        {
            if (!payload.ContainsKey(ModelField) && !payload.ContainsKey(DimensionsField))
            {
                return null;
            }

            throw new EmbeddingFingerprintException("The embedding fingerprint marker carries an incomplete payload.");
        }

        if (model.KindCase != Value.KindOneofCase.StringValue
            || dimensions.KindCase != Value.KindOneofCase.IntegerValue)
        {
            throw new EmbeddingFingerprintException("The embedding fingerprint marker carries malformed values.");
        }

        var provider = LegacyProvider;
        if (payload.TryGetValue(ProviderField, out var storedProvider))
        {
            if (storedProvider.KindCase != Value.KindOneofCase.StringValue)
            {
                throw new EmbeddingFingerprintException("The embedding fingerprint marker carries a malformed provider.");
            }

            provider = storedProvider.StringValue;
        }

        return new EmbeddingFingerprint(provider, model.StringValue, (int)dimensions.IntegerValue);
    }
}
