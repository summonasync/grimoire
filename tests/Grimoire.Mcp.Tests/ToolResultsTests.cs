using Grimoire.Core;
using ModelContextProtocol.Protocol;

namespace Grimoire.Mcp.Tests;

public sealed class ToolResultsTests
{
    [Fact]
    public async Task ExecuteAsync_ExceptionWhileCallerCancelled_PropagatesInsteadOfReporting()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<UpstreamUnavailableException>(() => ToolResults.ExecuteAsync(
            _ => throw new UpstreamUnavailableException("qdrant"),
            cancellation.Token));
    }

    [Fact]
    public async Task ExecuteAsync_ExceptionWithLiveCaller_MapsToErrorEnvelope()
    {
        var result = await ToolResults.ExecuteAsync(
            _ => throw new UpstreamUnavailableException("qdrant"),
            CancellationToken.None);

        result.IsError.ShouldBe(true);
        var (code, message, _) = result.Error();
        code.ShouldBe(ToolErrorCodes.UpstreamUnavailable);
        message.ShouldContain("qdrant");
        message.ShouldNotContain("Exception");
    }

    [Fact]
    public async Task ExecuteAsync_ReindexRequired_MapsToTypedEnvelope()
    {
        var result = await ToolResults.ExecuteAsync(
            _ => throw new ReindexRequiredException("Embedding model changed from 'old' to 'new' — run `grimoire reindex`."),
            CancellationToken.None);

        result.IsError.ShouldBe(true);
        var (code, message, _) = result.Error();
        code.ShouldBe(ToolErrorCodes.ReindexRequired);
        message.ShouldContain("run `grimoire reindex`");
        message.ShouldNotContain("Exception");
    }

    [Fact]
    public async Task ExecuteAsync_MissingKnowledgeRecord_MapsToRecordNotFound()
    {
        var missing = Guid.NewGuid();

        var result = await ToolResults.ExecuteAsync(
            _ => throw new KnowledgeRecordNotFoundException(missing),
            CancellationToken.None);

        result.IsError.ShouldBe(true);
        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        param.ShouldBe("id");
        message.ShouldContain(missing.ToString());
        message.ShouldContain("kn_search");
    }

    [Fact]
    public async Task ExecuteAsync_DanglingKnowledgeReference_MapsToRecordNotFound()
    {
        var ghost = Guid.NewGuid();

        var result = await ToolResults.ExecuteAsync(
            _ => throw new KnowledgeDanglingReferenceException($"Knowledge edge endpoints do not exist: {ghost}"),
            CancellationToken.None);

        result.IsError.ShouldBe(true);
        var (code, message, _) = result.Error();
        code.ShouldBe(ToolErrorCodes.RecordNotFound);
        message.ShouldContain(ghost.ToString());
        message.ShouldNotContain("Exception");
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentKnowledgeWrite_MapsToWriteConflict()
    {
        var id = Guid.NewGuid();

        var result = await ToolResults.ExecuteAsync(
            _ => throw new KnowledgeConcurrentWriteException(id, new InvalidOperationException("PK collision")),
            CancellationToken.None);

        result.IsError.ShouldBe(true);
        var (code, message, param) = result.Error();
        code.ShouldBe(ToolErrorCodes.WriteConflict);
        param.ShouldBe("id");
        message.ShouldContain(id.ToString());
        message.ShouldContain("retry");
        message.ShouldNotContain("Exception");
    }
}
