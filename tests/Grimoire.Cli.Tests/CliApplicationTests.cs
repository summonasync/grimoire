using Grimoire.Cli.Tests.Fakes;
using Grimoire.Core;
using Grimoire.Infrastructure.Memory;
using Grimoire.Mcp;
using Qdrant.Client.Grpc;
using Shouldly;
using Xunit;

namespace Grimoire.Cli.Tests;

public sealed class CliApplicationTests : IDisposable
{
    private readonly TestHost _host = new(
        new StubEmbeddings(new Dictionary<string, float[]>
        {
            ["deploy"] = [1f, 0f],
        }),
        projects: TestServices.DefaultProjects);

    [Fact]
    public async Task RunAsync_RoutesRememberAgainstFakes()
    {
        var code = await _host.RunAsync("remember", "deploy", "--scope", "session", "--session", "s1");

        code.ShouldBe(ExitCodes.Ok);
        _host.Store.Upserted.ShouldHaveSingleItem().Content.ShouldBe("deploy");
        _host.Output.ToString().ShouldContain("Remembered");
    }

    [Fact]
    public async Task RunAsync_RoutesRecallAgainstFakes()
    {
        _host.Store.Add("deploy on friday", [1f, 0f]);

        var code = await _host.RunAsync("recall", "deploy");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Embeddings.Requests.ShouldContain("deploy");
        _host.Output.ToString().ShouldContain("deploy on friday");
    }

    [Fact]
    public async Task RunAsync_RoutesListAgainstFakes()
    {
        var record = _host.Store.Add("deploy on friday", [1f, 0f]);

        var code = await _host.RunAsync("list");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Output.ToString().ShouldContain(record.Id.ToString());
    }

    [Fact]
    public async Task RunAsync_RoutesBriefAgainstFakes()
    {
        var code = await _host.RunAsync("brief");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Output.ToString().ShouldContain("facts: (empty)");
    }

    [Fact]
    public async Task RunAsync_RoutesForgetByIdAgainstFakes()
    {
        var record = _host.Store.Add("deploy on friday", [1f, 0f]);

        var code = await _host.RunAsync("forget", record.Id.ToString(), "--reason", "stale");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Store.Records.ShouldContain(stored => stored.Id == record.Id && stored.Status == MemoryStatus.Tombstoned);
    }

    [Fact]
    public async Task RunAsync_RoutesGcAgainstFakes()
    {
        var code = await _host.RunAsync("gc");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("expired sessions: 0, aged tombstones: 0");
    }

    [Fact]
    public async Task RunAsync_RoutesPersonaShowAgainstFakes()
    {
        var code = await _host.RunAsync("persona");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("identity:");
    }

    [Fact]
    public async Task RunAsync_RoutesStatsAgainstFakes()
    {
        var code = await _host.RunAsync("stats");

        code.ShouldBe(ExitCodes.Ok, _host.Output.ToString());
        _host.Output.ToString().ShouldContain("Pending compaction: 0");
    }

    [Fact]
    public async Task RunAsync_RoutesConfigPathAgainstFakes()
    {
        var code = await _host.RunAsync("config", "path");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().TrimEnd().ShouldBe(_host.ConfigPath);
    }

    [Fact]
    public async Task RunAsync_UnknownCommand_ExitsUsage()
    {
        var code = await _host.RunAsync("frobnicate");

        code.ShouldBe(ExitCodes.Usage);
        _host.Output.ToString().ShouldContain("error [usage]");
    }

    [Fact]
    public async Task RunAsync_NoArguments_PrintsHelpAndExitsZero()
    {
        var code = await _host.RunAsync();

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("Commands:");
    }

    [Fact]
    public async Task RunAsync_HelpTopic_PrintsCommandDetails()
    {
        var code = await _host.RunAsync("help", "remember");

        code.ShouldBe(ExitCodes.Ok);
        _host.Output.ToString().ShouldContain("--ttl");
    }

    [Fact]
    public async Task RunAsync_TypedUpstreamFailure_ExitsUpstreamUnavailableWithoutWriting()
    {
        _host.Embeddings.UnavailableText = "deploy";

        var code = await _host.RunAsync("remember", "deploy");

        code.ShouldBe(ExitCodes.UpstreamUnavailable);
        var output = _host.Output.ToString();
        output.ShouldContain("error [upstream_unavailable]");
        output.ShouldContain("Nothing was written");
        _host.Store.Upserted.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_ServeLaunchesApiHostAgainstFakesAndExitsCleanly()
    {
        using var host = new TestHost();
        var code = await CliApplication.RunAsync(["serve", "--web-root", Path.GetTempPath()], host.Env, new CancellationToken(canceled: true));

        code.ShouldBe(ExitCodes.Ok, host.Output.ToString());
    }

    [Fact]
    public async Task RunAsync_Serve_WhenEmbeddingModelChanged_RefusesToStart()
    {
        var db = new RecordingVectorDb { CollectionExists = true };
        await db.UpsertAsync("grimoire", [Marker("old-model", 4)], CancellationToken.None);
        using var host = new TestHost(db: db);

        var code = await CliApplication.RunAsync(["serve", "--web-root", Path.GetTempPath()], host.Env, new CancellationToken(canceled: true));

        code.ShouldBe(ExitCodes.ReindexRequired);
        var output = host.Output.ToString();
        output.ShouldContain("error [reindex_required]");
        output.ShouldContain("run `grimoire reindex`");
        output.ShouldNotContain("Serving");
    }

    private static PointStruct Marker(string model, int dimensions)
    {
        var marker = new PointStruct { Id = EmbeddingFingerprint.MarkerPointId, Vectors = new float[dimensions] };

        foreach (var pair in EmbeddingFingerprint.From("ollama", model, dimensions).ToPayload())
        {
            marker.Payload.Add(pair.Key, pair.Value);
        }

        return marker;
    }

    [Fact]
    public async Task RunAsync_McpLaunchesMcpHostAgainstFakesAndExitsCleanly()
    {
        using var host = new TestHost();
        var code = await CliApplication.RunAsync(["mcp"], host.Env, new CancellationToken(canceled: true));

        code.ShouldBe(ExitCodes.Ok, host.Output.ToString());
    }

    [Fact]
    public async Task RunAsync_UnknownEnvOverride_EmitsSingleUnknownEnvKeyMarker()
    {
        using var host = new TestHost(configEnvironment: new Dictionary<string, string> { ["GRIMOIRE_LOG"] = "debug" });

        var code = await host.RunAsync("stats");

        code.ShouldBe(ExitCodes.Config);
        MarkerLines(host.Output.ToString()).ShouldHaveSingleItem()
            .ShouldStartWith("mount_fail:unknown_env_key Environment override 'GRIMOIRE_LOG'");
    }

    [Fact]
    public async Task RunAsync_TypeIncompatibleEnvOverride_EmitsSingleConfigInvalidMarker()
    {
        using var host = new TestHost(configEnvironment: new Dictionary<string, string> { ["GRIMOIRE_SERVE__PORT"] = "not-a-number" });

        var code = await host.RunAsync("stats");

        code.ShouldBe(ExitCodes.Config);
        MarkerLines(host.Output.ToString()).ShouldHaveSingleItem()
            .ShouldStartWith("mount_fail:config_invalid ");
    }

    private static List<string> MarkerLines(string captured) =>
        captured.Split('\n').Where(line => line.StartsWith("mount_fail:") || line.StartsWith(BootMarkers.MountOkPrefix + " "))
            .Select(line => line.TrimEnd('\r'))
            .ToList();

    public void Dispose() => _host.Dispose();
}
