using Grimoire.Core;

namespace Grimoire.Mcp;

internal static class ToolErrorMapper
{
    public static ToolError Map(Exception exception) => exception switch
    {
        ProjectRegistryMutationException registryMutation => new ToolError(
            ToolErrorCodes.InvalidRequest,
            FirstLine(registryMutation.Message)).NothingApplied(),
        ProjectRegistryStaleException registryStale => new ToolError(
            ToolErrorCodes.InvalidRequest,
            FirstLine(registryStale.Message)).NothingApplied(),
        UpstreamUnavailableException upstream => new ToolError(
            ToolErrorCodes.UpstreamUnavailable,
            $"Upstream '{upstream.Upstream}' is unavailable: not reachable, it timed out, or it rejected the configured credentials. " +
            "Nothing was written by this call. Check the service and its configuration, then retry."),
        ReindexRequiredException reindexRequired => new ToolError(
            ToolErrorCodes.ReindexRequired,
            FirstLine(reindexRequired.Message)),
        KnowledgeRecordNotFoundException recordNotFound => new ToolError(
            ToolErrorCodes.RecordNotFound,
            FirstLine(recordNotFound.Message) + " Look the id up with kn_search or kn_top and retry. " +
            "Nothing was applied by this call.",
            "id"),
        KnowledgeDanglingReferenceException dangling => new ToolError(
            ToolErrorCodes.RecordNotFound,
            FirstLine(dangling.Message) + " Look every referenced id up with kn_search or kn_top and retry. " +
            "Nothing was applied by this call."),
        KnowledgeConcurrentWriteException writeConflict => new ToolError(
            ToolErrorCodes.WriteConflict,
            FirstLine(writeConflict.Message),
            "id"),
        KnowledgeSourceMemoryNotFoundException sourceMissing => new ToolError(
            ToolErrorCodes.RecordNotFound,
            FirstLine(sourceMissing.Message) + " Look the id up with memory_list or memory_history and retry. " +
            "Nothing was applied by this call.",
            "sourceMemoryId"),
        ArgumentException argumentException => new ToolError(
            ToolErrorCodes.InvalidRequest,
            FirstLine(argumentException.Message),
            argumentException.ParamName),
        System.Net.Http.HttpRequestException or System.Net.Sockets.SocketException or TaskCanceledException => new ToolError(
            ToolErrorCodes.UpstreamUnavailable,
            "An upstream service (embedding provider or vector store) is unreachable. Nothing was written by this call; retry when the service is back. " + FirstLine(exception.Message)),
        System.IO.FileNotFoundException or System.IO.DirectoryNotFoundException => new ToolError(
            ToolErrorCodes.InternalError,
            "A file or directory the process expected is missing — often the working directory was deleted under this session. " + FirstLine(exception.Message)),
        _ => new ToolError(
            ToolErrorCodes.InternalError,
            "Unexpected internal failure. " + FirstLine(exception.Message)),
    };

    private static string FirstLine(string message)
    {
        var line = message.Split('\n')[0].TrimEnd('\r');
        return string.IsNullOrWhiteSpace(line) ? "No diagnostics were provided." : line;
    }
}
