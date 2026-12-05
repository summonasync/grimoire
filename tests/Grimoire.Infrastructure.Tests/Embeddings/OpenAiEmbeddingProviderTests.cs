using System.Net;
using System.Net.Sockets;
using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Grimoire.Infrastructure.Embeddings;
using Grimoire.Infrastructure.Tests.Fakes;
using Shouldly;
using Xunit;

namespace Grimoire.Infrastructure.Tests.Embeddings;

public sealed class OpenAiEmbeddingProviderTests
{
    [Fact]
    public async Task Embed_WithSuccessfulResponse_ReturnsVector()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json(
            """{"object":"list","data":[{"object":"embedding","index":0,"embedding":[0.25,0.75]}],"model":"test-model"}"""));
        var provider = Provider(handler);

        var vector = await provider.EmbedAsync("hello", CancellationToken.None);

        vector.ToArray().ShouldBe(new float[] { 0.25f, 0.75f });
        handler.Requests.ShouldHaveSingleItem().RequestUri!.ToString().ShouldBe("http://llama.test:8082/v1/embeddings");
        var body = handler.Bodies[0];
        body.ShouldNotBeNull();
        body.ShouldContain("\"model\":\"test-model\"");
        body.ShouldContain("\"input\":\"hello\"");
    }

    [Fact]
    public async Task Embed_WhenEndpointUnreachable_ThrowsUpstreamUnavailable()
    {
        var handler = new FakeOllamaHandler(_ => throw new HttpRequestException("connection refused", inner: null));
        var provider = Provider(handler);

        var exception = await Should.ThrowAsync<UpstreamUnavailableException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));

        exception.Upstream.ShouldBe("openai");
        exception.InnerException.ShouldBeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task Embed_WhenSocketFails_ThrowsUpstreamUnavailable()
    {
        var handler = new FakeOllamaHandler(_ => throw new SocketException((int)SocketError.ConnectionRefused));
        var provider = Provider(handler);

        var exception = await Should.ThrowAsync<UpstreamUnavailableException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));

        exception.InnerException.ShouldBeOfType<SocketException>();
    }

    [Fact]
    public async Task Embed_WhenRequestTimesOut_ThrowsUpstreamUnavailable()
    {
        var handler = new FakeOllamaHandler(_ => throw new TaskCanceledException("timed out", new TimeoutException()));
        var provider = Provider(handler);

        var exception = await Should.ThrowAsync<UpstreamUnavailableException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));

        exception.InnerException.ShouldBeOfType<TaskCanceledException>();
    }

    [Fact]
    public async Task Embed_WhenCallerCancels_PropagatesCancellation()
    {
        var handler = new FakeOllamaHandler(_ => throw new TaskCanceledException("cancelled by caller"));
        var provider = Provider(handler);

        await Should.ThrowAsync<OperationCanceledException>(
            () => provider.EmbedAsync("hello", new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task Embed_WithHttpErrorStatus_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json(
            """{"error":{"message":"model not found","type":"invalid_request_error"}}""",
            HttpStatusCode.NotFound));
        var provider = Provider(handler);

        var exception = await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));

        exception.Message.ShouldContain("404");
    }

    [Fact]
    public async Task Embed_WithMalformedJson_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("<not json>"));
        var provider = Provider(handler);

        await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));
    }

    [Fact]
    public async Task Embed_WithMissingDataArray_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("""{"object":"list"}"""));
        var provider = Provider(handler);

        await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));
    }

    [Fact]
    public async Task Embed_WithEmptyDataArray_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("""{"object":"list","data":[]}"""));
        var provider = Provider(handler);

        await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));
    }

    [Fact]
    public async Task Embed_WithMissingEmbeddingArray_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("""{"data":[{"index":0}]}"""));
        var provider = Provider(handler);

        await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));
    }

    [Fact]
    public async Task Embed_WithEmptyEmbeddingArray_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("""{"data":[{"embedding":[]}]}"""));
        var provider = Provider(handler);

        await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));
    }

    [Fact]
    public async Task Embed_WithDimensionMismatch_ThrowsTypedResponseError()
    {
        var handler = new FakeOllamaHandler(_ => FakeOllamaHandler.Json("""{"data":[{"embedding":[0.1]}]}"""));
        var provider = Provider(handler);

        var exception = await Should.ThrowAsync<EmbeddingResponseException>(
            () => provider.EmbedAsync("hello", CancellationToken.None));

        exception.Message.ShouldContain("dimensions");
    }

    private static OpenAiEmbeddingProvider Provider(FakeOllamaHandler handler) =>
        new(new HttpClient(handler), new EmbeddingOptions
        {
            Provider = "openai",
            Endpoint = "http://llama.test:8082",
            Model = "test-model",
            Dimensions = 2,
        });
}
