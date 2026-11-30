using System.Net;
using Grimoire.Api.Contracts;
using Grimoire.Api.Querying;
using Grimoire.Api.Tomes;
using Grimoire.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Grimoire.Api.Endpoints;

internal static class KnowledgeEndpoints
{
    public static void MapKnowledgeEndpoints(
        this WebApplication app,
        IKnowledgeStore knowledge,
        KnowledgePromotionService promotions,
        ApiTomeResolver tomes,
        IMemoryStore memories)
    {
        app.MapGet("/api/knowledge", async ([AsParameters] KnowledgeListParams query, CancellationToken cancellationToken) =>
        {
            KnowledgeListQuery parsed;
            try
            {
                parsed = KnowledgeQueryParser.ParseList(query);
            }
            catch (KnowledgeQueryException ex)
            {
                return ApiResponses.Error(HttpStatusCode.BadRequest, ex.Code, ex.Message);
            }

            var records = new List<KnowledgeRecord>();
            await foreach (var record in knowledge.EnumerateAsync(parsed, cancellationToken))
            {
                records.Add(record);
            }

            return Results.Ok(new KnowledgeListResponse(parsed.Domain, records.Count, records));
        });

        app.MapGet("/api/knowledge/top", async (string? tome, int? limit, CancellationToken cancellationToken) =>
        {
            KnowledgeTopQuery parsed;
            try
            {
                parsed = KnowledgeQueryParser.ParseTop(tome, limit);
            }
            catch (KnowledgeQueryException ex)
            {
                return ApiResponses.Error(HttpStatusCode.BadRequest, ex.Code, ex.Message);
            }

            var records = await knowledge.TopAsync(parsed, cancellationToken);
            return Results.Ok(new KnowledgeTopResponse(parsed.Domain, records.Count, records));
        });

        app.MapGet("/api/knowledge/search", async (string? q, string? tome, int? limit, CancellationToken cancellationToken) =>
        {
            KnowledgeSearchQuery parsed;
            try
            {
                parsed = KnowledgeQueryParser.ParseSearch(q, tome, limit);
            }
            catch (KnowledgeQueryException ex)
            {
                return ApiResponses.Error(HttpStatusCode.BadRequest, ex.Code, ex.Message);
            }

            var matches = await knowledge.SearchAsync(parsed, cancellationToken);
            return Results.Ok(new KnowledgeSearchResponse(q!, parsed.Domain, matches.Count, matches));
        });

        app.MapGet("/api/knowledge/{id:guid}", async (Guid id, CancellationToken cancellationToken) =>
        {
            var record = await knowledge.GetAsync(id, cancellationToken);
            return record is null
                ? ApiResponses.Error(HttpStatusCode.NotFound, "not_found", $"Knowledge record '{id}' does not exist.")
                : Results.Ok(new KnowledgeDetailResponse(
                    record,
                    await knowledge.GetVersionsAsync(id, cancellationToken),
                    await knowledge.GetEdgesAsync(id, cancellationToken),
                    await knowledge.GetOutcomesAsync(id, cancellationToken)));
        });

        app.MapPost("/api/knowledge", async (UpsertKnowledgeRequest request, CancellationToken cancellationToken) =>
        {
            if (request.Confidence is < 0 or > 1)
            {
                return ApiResponses.Error(
                    HttpStatusCode.BadRequest,
                    "invalid_confidence",
                    $"confidence must be within 0..1 - got '{request.Confidence}'.");
            }

            if (request.Tome is { } requestedTome && !TomeKey.TryNormalize(requestedTome, out _))
            {
                return ApiResponses.Error(
                    HttpStatusCode.BadRequest,
                    "invalid_tome",
                    TomeParam.InvalidMessage("tome", requestedTome));
            }

            try
            {
                var tome = await tomes.ResolveAsync(request.Tome, cancellationToken);
                var actor = await tomes.ResolveActorAsync(cancellationToken);
                var record = await knowledge.SaveAsync(new KnowledgeRecordInput
                {
                    Id = request.Id,
                    Domain = tome,
                    Title = request.Title,
                    Body = request.Body,
                    Tags = request.Tags,
                    Source = request.Source,
                    Confidence = request.Confidence,
                    Actor = actor,
                }, cancellationToken);

                return request.Id is null
                    ? Results.Created($"/api/knowledge/{record.Id}", record)
                    : Results.Ok(record);
            }
            catch (Exception failure)
            {
                return KnowledgeErrors.From(failure);
            }
        });

        app.MapPost("/api/knowledge/promote", async (PromoteKnowledgeRequest request, CancellationToken cancellationToken) =>
        {
            if (request.Confidence is < 0 or > 1)
            {
                return ApiResponses.Error(
                    HttpStatusCode.BadRequest,
                    "invalid_confidence",
                    $"confidence must be within 0..1 - got '{request.Confidence}'.");
            }

            if (request.Tome is { } requestedTome && !TomeKey.TryNormalize(requestedTome, out _))
            {
                return ApiResponses.Error(
                    HttpStatusCode.BadRequest,
                    "invalid_tome",
                    TomeParam.InvalidMessage("tome", requestedTome));
            }

            try
            {
                var source = await memories.GetAsync(request.SourceMemoryId, cancellationToken)
                    ?? throw new KnowledgeSourceMemoryNotFoundException(request.SourceMemoryId);
                var tome = request.Tome is null ? source.Tome : await tomes.ResolveAsync(request.Tome, cancellationToken);
                var actor = await tomes.ResolveActorAsync(cancellationToken);
                var result = await promotions.PromoteAsync(new KnowledgePromotionRequest
                {
                    SourceMemoryId = source.Id,
                    Domain = tome,
                    Title = request.Title ?? KnowledgeTitles.Derive(source.Content),
                    Body = request.Body ?? source.Content,
                    Tags = request.Tags,
                    Confidence = request.Confidence ?? 0.5,
                    Actor = actor,
                }, cancellationToken);

                return Results.Created($"/api/knowledge/{result.Record.Id}", new PromoteKnowledgeResponse(result.Record, tome)
                {
                    NearDuplicates = result.NearMatches.Count == 0
                        ? null
                        : [.. result.NearMatches.Select(match => new NearDuplicateResponse(
                            match.MemoryId,
                            match.Similarity,
                            match.Snippet))],
                });
            }
            catch (Exception failure)
            {
                return KnowledgeErrors.From(failure);
            }
        });

        app.MapPost("/api/knowledge/{id:guid}/link", async (Guid id, LinkKnowledgeRequest request, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Relation))
            {
                return ApiResponses.Error(HttpStatusCode.BadRequest, "invalid_relation", "A relation label must not be blank.");
            }

            try
            {
                var actor = await tomes.ResolveActorAsync(cancellationToken);
                var edge = await knowledge.LinkAsync(new KnowledgeEdgeInput
                {
                    FromId = id,
                    ToId = request.ToId,
                    Relation = request.Relation,
                    Actor = actor,
                }, cancellationToken);
                return Results.Ok(edge);
            }
            catch (Exception failure)
            {
                return KnowledgeErrors.From(failure);
            }
        });

        app.MapPost("/api/knowledge/{id:guid}/outcome", async (Guid id, RecordKnowledgeOutcomeRequest request, CancellationToken cancellationToken) =>
        {
            if (!Enum.TryParse<KnowledgeVerdict>(request.Verdict, ignoreCase: true, out var verdict) || !Enum.IsDefined(verdict))
            {
                return ApiResponses.Error(
                    HttpStatusCode.BadRequest,
                    "invalid_verdict",
                    $"Unknown verdict '{request.Verdict}'. Use worked, failed or neutral.");
            }

            try
            {
                var actor = await tomes.ResolveActorAsync(cancellationToken);
                var outcome = await knowledge.AddOutcomeAsync(new KnowledgeOutcomeInput
                {
                    RecordId = id,
                    Verdict = verdict.ToString(),
                    Note = request.Note,
                    Actor = actor,
                }, cancellationToken);
                return Results.Created($"/api/knowledge/{id}", outcome);
            }
            catch (Exception failure)
            {
                return KnowledgeErrors.From(failure);
            }
        });
    }
}
