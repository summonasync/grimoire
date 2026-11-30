using System.Net;
using Grimoire.Api.Contracts;
using Grimoire.Core;
using Microsoft.AspNetCore.Http;

namespace Grimoire.Api.Endpoints;

internal static class KnowledgeErrors
{
    public static IResult From(Exception failure) => failure switch
    {
        KnowledgeRecordNotFoundException fault => ApiResponses.Error(HttpStatusCode.NotFound, "not_found", fault.Message),
        KnowledgeSourceMemoryNotFoundException fault => ApiResponses.Error(HttpStatusCode.NotFound, "not_found", fault.Message),
        KnowledgeDanglingReferenceException fault => ApiResponses.Error(HttpStatusCode.NotFound, "not_found", fault.Message),
        KnowledgeConcurrentWriteException fault => ApiResponses.Error(HttpStatusCode.Conflict, "concurrent_write", fault.Message),
        KnowledgeFtsUnavailableException fault => ApiResponses.Error(HttpStatusCode.ServiceUnavailable, "fts_unavailable", fault.Message),
        ArgumentException fault => ApiResponses.Error(HttpStatusCode.BadRequest, "invalid_knowledge", fault.Message),
        _ => throw failure,
    };
}
