using Grimoire.Core;
using Grimoire.Infrastructure.Configuration;
using Grimoire.Infrastructure.Embeddings;
using Grimoire.Infrastructure.Memory;
using Grimoire.Infrastructure.Network;
using Grimoire.Infrastructure.Processes;
using Grimoire.Infrastructure.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Grimoire.Cli.Tests;

public sealed class CliServicesTests
{
    [Fact]
    public void Build_ResolvesAdaptersAgainstConfiguredSettings()
    {
        using var provider = CliServices.Build(Options());

        provider.GetRequiredService<IMemoryStore>().ShouldBeOfType<QdrantMemoryStore>();
        provider.GetRequiredService<IEmbeddingProvider>().ShouldBeOfType<OllamaEmbeddingProvider>();
        provider.GetRequiredService<IClock>().ShouldBeOfType<SystemClock>();
        provider.GetRequiredService<QdrantCollectionBootstrapper>().ShouldNotBeNull();
        provider.GetRequiredService<IActorClaimProvider>().ShouldBeOfType<ActorClaimProvider>();
    }

    [Fact]
    public void Build_ResolvesTheOpenAiAdapterAgainstConfiguredProvider()
    {
        var options = new GrimoireOptions
        {
            DefaultTome = "platform",
            Embedding = new EmbeddingOptions { Provider = "openai", Endpoint = "http://llama.test:8082" },
        };

        using var provider = CliServices.Build(options);

        provider.GetRequiredService<IEmbeddingProvider>().ShouldBeOfType<OpenAiEmbeddingProvider>();
    }

    [Fact]
    public void Build_BindsEngineOptionsFromConfigNotDefaults()
    {
        using var provider = CliServices.Build(Options());

        var options = provider.GetRequiredService<MemoryEngineOptions>();
        options.DefaultTome.ShouldBe("platform");
        options.SessionTtlHours.ShouldBe(5);
        options.DedupSimilarityThreshold.ShouldBe(0.75);
        options.TombstoneRetentionDays.ShouldBe(9);
        options.RecencyHalfLives.ProjectDays.ShouldBe(21);
        options.RecencyHalfLives.SessionDays.ShouldBe(0.5);
    }

    [Fact]
    public void Build_RegistersFacesAsSingletons()
    {
        using var provider = CliServices.Build(Options());

        provider.GetRequiredService<MemoryService>().ShouldBeSameAs(provider.GetRequiredService<MemoryService>());
        provider.GetRequiredService<PersonaService>().ShouldBeSameAs(provider.GetRequiredService<PersonaService>());
    }

    [Fact]
    public void Build_ResolvesSessionRegistryAsOneSharedSingleton()
    {
        using var provider = CliServices.Build(Options());

        var registry = provider.GetRequiredService<ISessionRegistry>();
        registry.ShouldBeOfType<QdrantSessionStore>();
        provider.GetRequiredService<ISessionRegistry>().ShouldBeSameAs(registry);
    }

    [Fact]
    public void Build_ResolvesProcessAndProbePorts()
    {
        using var provider = CliServices.Build(Options());

        provider.GetRequiredService<IExternalProcess>().ShouldBeOfType<SystemProcess>();
        provider.GetRequiredService<IConsoleProbe>().ShouldBeOfType<LoopbackConsoleProbe>();
        provider.GetRequiredService<IHostNameResolver>().ShouldBeOfType<SystemHostNameResolver>();
        provider.GetRequiredService<IProjectRegistry>().ShouldBeOfType<LiveProjectRegistry>();
        provider.GetRequiredService<ProjectTagResolver>()
            .Resolve(MemoryScope.Project, null, "/opt/elsewhere")
            .Rejection.ShouldBe(ProjectTagRejection.Missing);
    }

    private static GrimoireOptions Options() => new()
    {
        DefaultTome = "platform",
        Memory = new MemoryOptions
        {
            SessionTtlHours = 5,
            DedupSimilarityThreshold = 0.75,
            TombstoneRetentionDays = 9,
            RecencyHalfLifeDays = new RecencyHalfLifeOptions { Project = 21 },
        },
    };
}
