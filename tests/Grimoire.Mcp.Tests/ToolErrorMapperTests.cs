using Grimoire.Mcp;
using Shouldly;
using Xunit;

namespace Grimoire.Mcp.Tests;

public sealed class ToolErrorMapperTests
{
    [Fact]
    public void Map_WithMissingFileException_NamesTheDeletedDirectoryCase()
    {
        var error = ToolErrorMapper.Map(new FileNotFoundException());

        error.Code.ShouldBe(ToolErrorCodes.InternalError);
        error.Message.ShouldStartWith("A file or directory the process expected is missing");
    }

    [Fact]
    public void Map_WithMissingDirectoryException_LandsInTheSameArm()
    {
        var error = ToolErrorMapper.Map(new DirectoryNotFoundException());

        error.Code.ShouldBe(ToolErrorCodes.InternalError);
        error.Message.ShouldStartWith("A file or directory the process expected is missing");
    }
}
