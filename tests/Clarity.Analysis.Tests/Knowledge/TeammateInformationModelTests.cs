using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.Tests.Knowledge;

public sealed class TeammateInformationModelTests
{
    [Fact]
    public void IsCreditableAt_BeforeLatencyElapses_ReturnsFalse()
    {
        var teammateSightingTimestamp = 100_000L;
        var queryTimestamp = teammateSightingTimestamp + 1000; // only 1s later, latency is 2.5s

        Assert.False(TeammateInformationModel.IsCreditableAt(teammateSightingTimestamp, queryTimestamp));
    }

    [Fact]
    public void IsCreditableAt_ExactlyAtLatencyBoundary_ReturnsTrue()
    {
        var teammateSightingTimestamp = 100_000L;
        var queryTimestamp = TeammateInformationModel.EarliestCreditableTimestamp(teammateSightingTimestamp);

        Assert.True(TeammateInformationModel.IsCreditableAt(teammateSightingTimestamp, queryTimestamp));
    }

    [Fact]
    public void IsCreditableAt_WellAfterLatencyElapses_ReturnsTrue()
    {
        var teammateSightingTimestamp = 100_000L;
        var queryTimestamp = teammateSightingTimestamp + 30_000; // 30s later

        Assert.True(TeammateInformationModel.IsCreditableAt(teammateSightingTimestamp, queryTimestamp));
    }
}
