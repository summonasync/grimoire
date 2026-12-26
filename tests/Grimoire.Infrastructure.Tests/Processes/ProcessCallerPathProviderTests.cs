using Grimoire.Infrastructure.Processes;
using Shouldly;
using Xunit;

namespace Grimoire.Infrastructure.Tests.Processes;

public sealed class ProcessCallerPathProviderTests
{
    [Fact]
    public void Path_WithLiveDirectory_ReturnsTheProcessCurrentDirectory()
    {
        new ProcessCallerPathProvider().Path.ShouldBe(Environment.CurrentDirectory);
    }
}
