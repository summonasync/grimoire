using System.Globalization;
using System.Runtime.CompilerServices;
using Grimoire.Core;
using Microsoft.Data.Sqlite;

namespace Grimoire.Infrastructure.Knowledge;

public sealed class SqliteKnowledgeStore : IKnowledgeStore
{
    private const int BusyTimeoutMilliseconds = 5000;

    private const string RecordColumns = """
        r.id, r.domain, r.title, r.body, r.tags, r.source, r.confidence, r.actor_alias, r.actor_vendor,
        r.created_at, r.updated_at, r.version, r.worked_count, r.failed_count, r.last_outcome_at
        """;

    private const string SearchSql = $"""
        SELECT {RecordColumns}, bm25(knowledge_fts) AS relevance
        FROM knowledge_fts
        JOIN knowledge_records AS r ON r.id = knowledge_fts.record_id
        WHERE knowledge_fts MATCH $match
        ORDER BY relevance
        LIMIT $limit;
        """;

    private const string FilteredSearchSql = $"""
        SELECT {RecordColumns}, bm25(knowledge_fts) AS relevance
        FROM knowledge_fts
        JOIN knowledge_records AS r ON r.id = knowledge_fts.record_id
        WHERE knowledge_fts MATCH $match AND r.domain = $domain
        ORDER BY relevance
        LIMIT $limit;
        """;

    private const string TopSql = $"""
        SELECT {RecordColumns}
        FROM knowledge_records AS r
        WHERE r.domain = $domain
        ORDER BY r.confidence DESC, r.updated_at DESC, r.rowid DESC
        LIMIT $limit;
        """;

    private const string PolicySql = $"""
        SELECT {RecordColumns}
        FROM knowledge_records AS r
        WHERE r.domain = $domain
          AND EXISTS (SELECT 1 FROM json_each(r.tags) WHERE json_each.value = $tag)
        ORDER BY r.failed_count DESC, r.confidence DESC, r.rowid DESC;
        """;

    private const string SourceSql = $"""
        SELECT {RecordColumns}
        FROM knowledge_records AS r
        WHERE r.source = $source
        ORDER BY r.rowid
        LIMIT 1;
        """;

    private readonly SqliteConnectionStringBuilder _connectionString;
    private readonly IClock _clock;

    public SqliteKnowledgeStore(string databasePath, IClock clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _clock = clock;
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = true };
        using var connection = Open();
        KnowledgeSchema.Ensure(connection);
    }

    public async Task<KnowledgeRecord> SaveAsync(KnowledgeRecordInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var title = RequireText(input.Title);
        var body = RequireText(input.Body);
        var domain = RequireText(input.Domain);
        RequireActor(input.Actor);
        var now = _clock.UtcNow;

        await using var connection = Open();
        await using var transaction = connection.BeginTransaction();
        var record = input.Id is { } id
            ? await RewriteAsync(connection, transaction, input, id, title, body, domain, now, cancellationToken)
            : await InsertAsync(connection, transaction, input, title, body, domain, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return record;
    }

    public async Task<KnowledgeRecord?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = Command(connection, $"SELECT {RecordColumns} FROM knowledge_records AS r WHERE r.id = $id;");
        Bind(command, "$id", id.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? KnowledgeRowMapper.Record(reader) : null;
    }

    public async Task<KnowledgeRecord?> FindBySourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        await using var connection = Open();
        await using var command = Command(connection, SourceSql);
        Bind(command, "$source", source);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? KnowledgeRowMapper.Record(reader) : null;
    }

    public async IAsyncEnumerable<KnowledgeRecord> EnumerateAsync(
        KnowledgeListQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string>();
        var parameters = new List<(string Name, object? Value)>();
        if (query.Domain is { } domain)
        {
            where.Add("r.domain = $domain");
            parameters.Add(("$domain", domain));
        }

        for (var index = 0; index < query.Tags.Count; index++)
        {
            where.Add($"EXISTS (SELECT 1 FROM json_each(r.tags) WHERE json_each.value = $tag{index})");
            parameters.Add(($"$tag{index}", query.Tags[index]));
        }

        if (query.Actor is { } actor)
        {
            where.Add("r.actor_alias = $actor");
            parameters.Add(("$actor", actor));
        }

        if (query.CreatedAfter is { } after)
        {
            where.Add("r.created_at >= $created_after");
            parameters.Add(("$created_after", Moment(after)));
        }

        if (query.CreatedBefore is { } before)
        {
            where.Add("r.created_at < $created_before");
            parameters.Add(("$created_before", Moment(before)));
        }

        var filter = where.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", where)}";
        var cap = query.Limit is { } limit and > 0 ? $" LIMIT {limit}" : string.Empty;
        var sql = $"SELECT {RecordColumns} FROM knowledge_records AS r{filter} ORDER BY r.created_at DESC, r.rowid DESC{cap};";

        await using var connection = Open();
        await using var command = Command(connection, sql);
        foreach (var (name, value) in parameters)
        {
            Bind(command, name, value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            yield return KnowledgeRowMapper.Record(reader);
        }
    }

    public async Task<IReadOnlyList<KnowledgeRecordVersion>> GetVersionsAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = Command(connection, """
            SELECT record_id, version, title, body, tags, actor_alias, actor_vendor, saved_at
            FROM knowledge_record_versions
            WHERE record_id = $id
            ORDER BY version DESC;
            """);
        Bind(command, "$id", id.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var versions = new List<KnowledgeRecordVersion>();
        while (await reader.ReadAsync(cancellationToken))
        {
            versions.Add(KnowledgeRowMapper.Version(reader));
        }

        return versions;
    }

    public async Task<IReadOnlyList<KnowledgeMatch>> SearchAsync(KnowledgeSearchQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var match = FtsMatchBuilder.Build(query.Text);
        if (match is null)
        {
            return [];
        }

        await using var connection = Open();
        await using var command = Command(connection, query.Domain is null ? SearchSql : FilteredSearchSql);
        Bind(command, "$match", match);
        Bind(command, "$limit", query.Limit > 0 ? query.Limit : KnowledgeSearchQuery.DefaultLimit);
        if (query.Domain is { } domain)
        {
            Bind(command, "$domain", domain);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var matches = new List<KnowledgeMatch>();
        while (await reader.ReadAsync(cancellationToken))
        {
            matches.Add(new KnowledgeMatch
            {
                Record = KnowledgeRowMapper.Record(reader),
                Score = -reader.GetDouble(reader.GetOrdinal("relevance")),
            });
        }

        return matches;
    }

    public async Task<IReadOnlyList<KnowledgeRecord>> TopAsync(KnowledgeTopQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var connection = Open();
        await using var command = Command(connection, TopSql);
        Bind(command, "$domain", query.Domain);
        Bind(command, "$limit", query.Limit > 0 ? query.Limit : KnowledgeSearchQuery.DefaultLimit);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var records = new List<KnowledgeRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(KnowledgeRowMapper.Record(reader));
        }

        return records;
    }

    public async Task<IReadOnlyList<KnowledgeRecord>> PolicyAsync(string domain, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        await using var connection = Open();
        await using var command = Command(connection, PolicySql);
        Bind(command, "$domain", domain);
        Bind(command, "$tag", KnowledgeTags.Policy);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var records = new List<KnowledgeRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(KnowledgeRowMapper.Record(reader));
        }

        return records;
    }

    public async Task<KnowledgeEdge> LinkAsync(KnowledgeEdgeInput edge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edge);
        var relation = RequireText(edge.Relation);
        RequireActor(edge.Actor);

        await using var connection = Open();
        await using var transaction = connection.BeginTransaction();
        await RejectDanglingAsync(connection, transaction, [edge.FromId, edge.ToId], cancellationToken);

        if (await FindEdgeAsync(connection, transaction, edge.FromId, edge.ToId, relation, cancellationToken) is { } existing)
        {
            await transaction.CommitAsync(cancellationToken);
            return existing;
        }

        var linked = new KnowledgeEdge
        {
            Id = Guid.NewGuid(),
            FromId = edge.FromId,
            ToId = edge.ToId,
            Relation = relation,
            Actor = edge.Actor,
            CreatedAt = _clock.UtcNow,
        };
        await using (var command = Command(connection, """
            INSERT INTO knowledge_edges (id, from_id, to_id, relation, actor_alias, actor_vendor, created_at)
            VALUES ($id, $from_id, $to_id, $relation, $alias, $vendor, $created_at);
            """, transaction))
        {
            Bind(command, "$id", linked.Id.ToString());
            Bind(command, "$from_id", linked.FromId.ToString());
            Bind(command, "$to_id", linked.ToId.ToString());
            Bind(command, "$relation", linked.Relation);
            BindActor(command, linked.Actor);
            Bind(command, "$created_at", Moment(linked.CreatedAt));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return linked;
    }

    public async Task<IReadOnlyList<KnowledgeEdge>> GetEdgesAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = Command(connection, """
            SELECT id, from_id, to_id, relation, actor_alias, actor_vendor, created_at
            FROM knowledge_edges
            WHERE from_id = $id OR to_id = $id
            ORDER BY created_at DESC, rowid DESC;
            """);
        Bind(command, "$id", id.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var edges = new List<KnowledgeEdge>();
        while (await reader.ReadAsync(cancellationToken))
        {
            edges.Add(KnowledgeRowMapper.Edge(reader));
        }

        return edges;
    }

    public async Task<KnowledgeOutcome> AddOutcomeAsync(KnowledgeOutcomeInput outcome, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        var verdict = RequireText(outcome.Verdict);
        RequireActor(outcome.Actor);

        await using var connection = Open();
        await using var transaction = connection.BeginTransaction();
        _ = await ReadRecordAsync(connection, transaction, outcome.RecordId, cancellationToken)
            ?? throw new KnowledgeRecordNotFoundException(outcome.RecordId);

        var recorded = new KnowledgeOutcome
        {
            Id = Guid.NewGuid(),
            RecordId = outcome.RecordId,
            Verdict = verdict,
            Note = outcome.Note,
            Actor = outcome.Actor,
            CreatedAt = _clock.UtcNow,
        };
        await using (var command = Command(connection, """
            INSERT INTO knowledge_outcomes (id, record_id, verdict, note, actor_alias, actor_vendor, created_at)
            VALUES ($id, $record_id, $verdict, $note, $alias, $vendor, $created_at);
            """, transaction))
        {
            Bind(command, "$id", recorded.Id.ToString());
            Bind(command, "$record_id", recorded.RecordId.ToString());
            Bind(command, "$verdict", recorded.Verdict);
            Bind(command, "$note", recorded.Note);
            BindActor(command, recorded.Actor);
            Bind(command, "$created_at", Moment(recorded.CreatedAt));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var command = Command(connection, """
            UPDATE knowledge_records
            SET worked_count = worked_count + $worked,
                failed_count = failed_count + $failed,
                last_outcome_at = $last_outcome_at
            WHERE id = $id;
            """, transaction))
        {
            Bind(command, "$worked", Matches(recorded.Verdict, KnowledgeVerdict.Worked) ? 1 : 0);
            Bind(command, "$failed", Matches(recorded.Verdict, KnowledgeVerdict.Failed) ? 1 : 0);
            Bind(command, "$last_outcome_at", Moment(recorded.CreatedAt));
            Bind(command, "$id", recorded.RecordId.ToString());
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return recorded;
    }

    public async Task<IReadOnlyList<KnowledgeOutcome>> GetOutcomesAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = Command(connection, """
            SELECT id, record_id, verdict, note, actor_alias, actor_vendor, created_at
            FROM knowledge_outcomes
            WHERE record_id = $id
            ORDER BY created_at DESC, rowid DESC;
            """);
        Bind(command, "$id", id.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var outcomes = new List<KnowledgeOutcome>();
        while (await reader.ReadAsync(cancellationToken))
        {
            outcomes.Add(KnowledgeRowMapper.Outcome(reader));
        }

        return outcomes;
    }

    private async Task<KnowledgeRecord> InsertAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        KnowledgeRecordInput input,
        string title,
        string body,
        string domain,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var created = new KnowledgeRecord
        {
            Id = Guid.NewGuid(),
            Domain = domain,
            Title = title,
            Body = body,
            Tags = input.Tags,
            Source = input.Source,
            Confidence = input.Confidence,
            Actor = input.Actor,
            CreatedAt = now,
            UpdatedAt = now,
            Version = 1,
        };
        await using (var command = Command(connection, """
            INSERT INTO knowledge_records (id, domain, title, body, tags, source, confidence, actor_alias, actor_vendor, created_at, updated_at, version)
            VALUES ($id, $domain, $title, $body, $tags, $source, $confidence, $alias, $vendor, $created_at, $updated_at, $version);
            """, transaction))
        {
            Bind(command, "$id", created.Id.ToString());
            Bind(command, "$domain", created.Domain);
            Bind(command, "$title", created.Title);
            Bind(command, "$body", created.Body);
            Bind(command, "$tags", KnowledgeRowMapper.TagsToJson(created.Tags));
            Bind(command, "$source", created.Source);
            Bind(command, "$confidence", created.Confidence);
            BindActor(command, created.Actor);
            Bind(command, "$created_at", Moment(created.CreatedAt));
            Bind(command, "$updated_at", Moment(created.UpdatedAt));
            Bind(command, "$version", created.Version);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await IndexAsync(connection, transaction, created.Id, created.Title, created.Body, cancellationToken);
        return created;
    }

    private async Task<KnowledgeRecord> RewriteAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        KnowledgeRecordInput input,
        Guid id,
        string title,
        string body,
        string domain,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var current = await ReadRecordAsync(connection, transaction, id, cancellationToken)
            ?? throw new KnowledgeRecordNotFoundException(id);
        var updated = current with
        {
            Domain = domain,
            Title = title,
            Body = body,
            Tags = input.Tags,
            Source = input.Source,
            Confidence = input.Confidence,
            Actor = input.Actor,
            UpdatedAt = now,
            Version = current.Version + 1,
        };

        await using (var snapshot = Command(connection, """
            INSERT INTO knowledge_record_versions (record_id, version, title, body, tags, actor_alias, actor_vendor, saved_at)
            VALUES ($record_id, $version, $title, $body, $tags, $alias, $vendor, $saved_at);
            """, transaction))
        {
            Bind(snapshot, "$record_id", current.Id.ToString());
            Bind(snapshot, "$version", current.Version);
            Bind(snapshot, "$title", current.Title);
            Bind(snapshot, "$body", current.Body);
            Bind(snapshot, "$tags", KnowledgeRowMapper.TagsToJson(current.Tags));
            BindActor(snapshot, current.Actor);
            Bind(snapshot, "$saved_at", Moment(now));
            try
            {
                await snapshot.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqliteException collision) when (collision.SqliteErrorCode is 19 or 5)
            {
                throw new KnowledgeConcurrentWriteException(id, collision);
            }
        }

        await using (var rewrite = Command(connection, """
            UPDATE knowledge_records
            SET domain = $domain, title = $title, body = $body, tags = $tags, source = $source, confidence = $confidence,
                actor_alias = $alias, actor_vendor = $vendor, updated_at = $updated_at, version = $version
            WHERE id = $id;
            """, transaction))
        {
            Bind(rewrite, "$domain", updated.Domain);
            Bind(rewrite, "$title", updated.Title);
            Bind(rewrite, "$body", updated.Body);
            Bind(rewrite, "$tags", KnowledgeRowMapper.TagsToJson(updated.Tags));
            Bind(rewrite, "$source", updated.Source);
            Bind(rewrite, "$confidence", updated.Confidence);
            BindActor(rewrite, updated.Actor);
            Bind(rewrite, "$updated_at", Moment(updated.UpdatedAt));
            Bind(rewrite, "$version", updated.Version);
            Bind(rewrite, "$id", updated.Id.ToString());
            await rewrite.ExecuteNonQueryAsync(cancellationToken);
        }

        await IndexAsync(connection, transaction, updated.Id, updated.Title, updated.Body, cancellationToken);
        return updated;
    }

    private static async Task IndexAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid id,
        string title,
        string body,
        CancellationToken cancellationToken)
    {
        await using var command = Command(connection, """
            DELETE FROM knowledge_fts WHERE record_id = $id;
            INSERT INTO knowledge_fts (record_id, title, body) VALUES ($id, $title, $body);
            """, transaction);
        Bind(command, "$id", id.ToString());
        Bind(command, "$title", title);
        Bind(command, "$body", body);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<KnowledgeRecord?> ReadRecordAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid id,
        CancellationToken cancellationToken)
    {
        await using var command = Command(connection, $"SELECT {RecordColumns} FROM knowledge_records AS r WHERE r.id = $id;", transaction);
        Bind(command, "$id", id.ToString());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? KnowledgeRowMapper.Record(reader) : null;
    }

    private static async Task<KnowledgeEdge?> FindEdgeAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Guid fromId,
        Guid toId,
        string relation,
        CancellationToken cancellationToken)
    {
        await using var command = Command(connection, """
            SELECT id, from_id, to_id, relation, actor_alias, actor_vendor, created_at
            FROM knowledge_edges
            WHERE from_id = $from_id AND to_id = $to_id AND relation = $relation
            LIMIT 1;
            """, transaction);
        Bind(command, "$from_id", fromId.ToString());
        Bind(command, "$to_id", toId.ToString());
        Bind(command, "$relation", relation);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? KnowledgeRowMapper.Edge(reader) : null;
    }

    private static async Task RejectDanglingAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyList<Guid> endpoints,
        CancellationToken cancellationToken)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        await using (var command = Command(connection, "SELECT id FROM knowledge_records WHERE id IN ($first, $second);", transaction))
        {
            Bind(command, "$first", endpoints[0].ToString());
            Bind(command, "$second", endpoints.Count > 1 ? endpoints[1].ToString() : endpoints[0].ToString());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                found.Add(reader.GetString(0));
            }
        }

        var missing = endpoints.Where(id => !found.Contains(id.ToString())).Distinct().ToList();
        if (missing.Count > 0)
        {
            throw new KnowledgeDanglingReferenceException(
                $"Knowledge edge endpoints do not exist: {string.Join(", ", missing.Select(id => id.ToString()))}");
        }
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString.ToString());
        connection.Open();
        using var pragmas = connection.CreateCommand();
        pragmas.CommandText = $"PRAGMA foreign_keys = ON; PRAGMA busy_timeout = {BusyTimeoutMilliseconds};";
        pragmas.ExecuteNonQuery();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, string text, SqliteTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandText = text;
        command.Transaction = transaction;
        return command;
    }

    private static void Bind(SqliteCommand command, string name, object? value) =>
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);

    private static void BindActor(SqliteCommand command, MemoryActor actor)
    {
        Bind(command, "$alias", actor.Alias);
        Bind(command, "$vendor", actor.Vendor);
    }

    private static string Moment(DateTimeOffset moment) => moment.ToString("O", CultureInfo.InvariantCulture);

    private static bool Matches(string verdict, KnowledgeVerdict expected) =>
        verdict.Equals(expected.ToString(), StringComparison.OrdinalIgnoreCase);

    private static string RequireText(string value, [CallerArgumentExpression(nameof(value))] string? name = null) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A knowledge text field must not be blank.", name)
            : value;

    private static void RequireActor(MemoryActor actor)
    {
        if (string.IsNullOrWhiteSpace(actor.Alias))
        {
            throw new ArgumentException("A knowledge write must carry an actor alias.");
        }
    }
}
