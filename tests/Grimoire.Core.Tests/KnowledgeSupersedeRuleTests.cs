using Shouldly;
using Xunit;

namespace Grimoire.Core.Tests;

public sealed class KnowledgeSupersedeRuleTests
{
    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(4, 1, true)]
    [InlineData(7, 2, true)]
    [InlineData(5, 1, true)]
    [InlineData(3, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 0, false)]
    public void Flags_PinsTheTwoFailuresAndThreeToOneLine(int failedCount, int workedCount, bool expected) =>
        KnowledgeSupersedeRule.Flags(workedCount, failedCount).ShouldBe(expected);

    [Fact]
    public void Flags_ReadsTheDenormalizedAggregatesOffTheRecord()
    {
        var record = new KnowledgeRecord
        {
            Id = Guid.NewGuid(),
            Domain = "dev",
            Title = "counted",
            Body = "body",
            Actor = MemoryActor.Human,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            Version = 1,
            WorkedCount = 1,
            FailedCount = 4,
        };

        KnowledgeSupersedeRule.Flags(record).ShouldBeTrue();
        KnowledgeSupersedeRule.Flags(record with { WorkedCount = 2 }).ShouldBeFalse();
    }
}
