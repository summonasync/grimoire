using Grimoire.Infrastructure.Configuration;
using Shouldly;
using Xunit;

namespace Grimoire.Infrastructure.Tests.Configuration;

public sealed class KnowledgeDatabasePathTests
{
    [Theory]
    [InlineData("/home/owner/.grimoire/config.json")]
    [InlineData("/home/owner/.grimoire/other.json")]
    public void Resolve_WithoutConfiguration_PutsDatabaseBesideTheConfigFile(string configPath)
    {
        var resolved = KnowledgeDatabasePath.Resolve(null, configPath);

        resolved.ShouldBe(Path.Combine(Path.GetDirectoryName(configPath)!, KnowledgeDatabasePath.FileName));
    }

    [Fact]
    public void Resolve_WithBlankConfiguration_FallsBackBesideTheConfigFile()
    {
        var resolved = KnowledgeDatabasePath.Resolve("", "/home/owner/.grimoire/config.json");

        resolved.ShouldBe("/home/owner/.grimoire/knowledge.db");
    }

    [Fact]
    public void Resolve_WithNullConfigPath_FallsBackBesideTheDefaultConfig()
    {
        var resolved = KnowledgeDatabasePath.Resolve(null, null);

        resolved.ShouldBe(Path.Combine(
            Path.GetDirectoryName(ConfigLoader.DefaultPath)!,
            KnowledgeDatabasePath.FileName));
    }

    [Fact]
    public void Resolve_WithBlankConfigPath_FallsBackBesideTheDefaultConfig()
    {
        var resolved = KnowledgeDatabasePath.Resolve("", " ");

        resolved.ShouldBe(Path.Combine(
            Path.GetDirectoryName(ConfigLoader.DefaultPath)!,
            KnowledgeDatabasePath.FileName));
    }

    [Fact]
    public void Resolve_WithConfiguredPath_KeepsItVerbatim()
    {
        var resolved = KnowledgeDatabasePath.Resolve("/var/grimoire/knowledge.db", "/home/owner/.grimoire/config.json");

        resolved.ShouldBe("/var/grimoire/knowledge.db");
    }
}
