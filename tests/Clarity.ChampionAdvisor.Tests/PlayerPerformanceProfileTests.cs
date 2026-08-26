using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;

namespace Clarity.ChampionAdvisor.Tests;

public sealed class PlayerPerformanceProfileTests
{
    [Fact]
    public void Compute_NoSamples_ReturnsZeroedResult()
    {
        var result = PlayerPerformanceProfile.Compute([]);

        Assert.Equal(0, result.GamesSampled);
        Assert.Equal(0m, result.WinRate);
        Assert.Equal(0m, result.AverageKda);
        Assert.Equal(0m, result.AverageCsPerMinute);
        Assert.Equal(0m, result.KillParticipation);
        Assert.Equal(0m, result.ObjectiveParticipation);
        Assert.Equal(3, result.PhaseBreakdown.Count);
    }

    [Fact]
    public void Compute_SingleMatchSpanningAllThreePhases_ComputesExactNumbers()
    {
        var sample = new PerformanceMatchSample
        {
            Win = true,
            DurationSeconds = 1800, // 30 minutes
            Kills = 5,
            Deaths = 2,
            Assists = 7,
            TeamKills = 20,
            ObjectivesCredited = 3,
            TeamObjectivesSecured = 8,
            MinuteSnapshots =
            [
                new() { MinuteMark = 0, CumulativeCs = 0, CumulativeGold = 500, CumulativeXp = 0 },
                new() { MinuteMark = 14, CumulativeCs = 100, CumulativeGold = 4000, CumulativeXp = 6000 },
                new() { MinuteMark = 25, CumulativeCs = 180, CumulativeGold = 8000, CumulativeXp = 11000 },
                new() { MinuteMark = 30, CumulativeCs = 220, CumulativeGold = 10500, CumulativeXp = 13500 },
            ],
        };

        var result = PlayerPerformanceProfile.Compute([sample]);

        Assert.Equal(1, result.GamesSampled);
        Assert.Equal(1.0m, result.WinRate);
        Assert.Equal(6.0m, result.AverageKda); // (5+7)/2
        Assert.Equal(0.6m, result.KillParticipation); // (5+7)/20
        Assert.Equal(0.375m, result.ObjectiveParticipation); // 3/8
        Assert.Equal(220m / 30m, result.AverageCsPerMinute);

        var early = result.PhaseBreakdown[GamePhase.Early];
        Assert.Equal(100m / 14m, early.CsPerMinute);
        Assert.Equal(3500m / 14m, early.GoldPerMinute);
        Assert.Equal(6000m / 14m, early.XpPerMinute);

        var mid = result.PhaseBreakdown[GamePhase.Mid];
        Assert.Equal(80m / 11m, mid.CsPerMinute); // (180-100)/(25-14)
        Assert.Equal(4000m / 11m, mid.GoldPerMinute);
        Assert.Equal(5000m / 11m, mid.XpPerMinute);

        var late = result.PhaseBreakdown[GamePhase.Late];
        Assert.Equal(40m / 5m, late.CsPerMinute); // (220-180)/(30-25)
        Assert.Equal(2500m / 5m, late.GoldPerMinute);
        Assert.Equal(2500m / 5m, late.XpPerMinute);
    }

    [Fact]
    public void Compute_ShortMatchEndingInEarlyPhase_DoesNotContributeToMidOrLatePhase()
    {
        var sample = new PerformanceMatchSample
        {
            Win = false,
            DurationSeconds = 600, // 10 minutes — never reaches EarlyGameEndMinute (14)
            Kills = 0,
            Deaths = 1,
            Assists = 0,
            TeamKills = 5,
            ObjectivesCredited = 0,
            TeamObjectivesSecured = 2,
            MinuteSnapshots =
            [
                new() { MinuteMark = 0, CumulativeCs = 0, CumulativeGold = 500, CumulativeXp = 0 },
                new() { MinuteMark = 10, CumulativeCs = 60, CumulativeGold = 2500, CumulativeXp = 3000 },
            ],
        };

        var result = PlayerPerformanceProfile.Compute([sample]);

        var early = result.PhaseBreakdown[GamePhase.Early];
        Assert.Equal(60m / 10m, early.CsPerMinute);

        var mid = result.PhaseBreakdown[GamePhase.Mid];
        Assert.Equal(0m, mid.CsPerMinute);
        Assert.Equal(0m, mid.GoldPerMinute);

        var late = result.PhaseBreakdown[GamePhase.Late];
        Assert.Equal(0m, late.CsPerMinute);
    }

    [Fact]
    public void Compute_ZeroDeathsAcrossAllGames_KdaEqualsKillsPlusAssists()
    {
        var sample = new PerformanceMatchSample
        {
            Win = true,
            DurationSeconds = 1200,
            Kills = 4,
            Deaths = 0,
            Assists = 6,
            TeamKills = 15,
            ObjectivesCredited = 1,
            TeamObjectivesSecured = 4,
            MinuteSnapshots = [new() { MinuteMark = 0, CumulativeCs = 0, CumulativeGold = 500, CumulativeXp = 0 }],
        };

        var result = PlayerPerformanceProfile.Compute([sample]);

        Assert.Equal(10m, result.AverageKda); // 4+6, guarded against divide-by-zero
    }

    [Fact]
    public void Compute_MultipleMatches_AggregatesTotalsAcrossGamesRatherThanAveragingPerGameRatios()
    {
        // Game 1 has zero deaths (an edge case that would blow up a naive per-game-average approach);
        // aggregate-then-divide is the only way both games combine to exactly 6.0.
        var game1 = new PerformanceMatchSample
        {
            Win = true,
            DurationSeconds = 1200,
            Kills = 5,
            Deaths = 0,
            Assists = 3,
            TeamKills = 10,
            ObjectivesCredited = 1,
            TeamObjectivesSecured = 2,
            MinuteSnapshots = [new() { MinuteMark = 0, CumulativeCs = 0, CumulativeGold = 0, CumulativeXp = 0 }],
        };
        var game2 = new PerformanceMatchSample
        {
            Win = false,
            DurationSeconds = 1200,
            Kills = 2,
            Deaths = 2,
            Assists = 2,
            TeamKills = 10,
            ObjectivesCredited = 1,
            TeamObjectivesSecured = 2,
            MinuteSnapshots = [new() { MinuteMark = 0, CumulativeCs = 0, CumulativeGold = 0, CumulativeXp = 0 }],
        };

        var result = PlayerPerformanceProfile.Compute([game1, game2]);

        Assert.Equal(2, result.GamesSampled);
        Assert.Equal(0.5m, result.WinRate);
        Assert.Equal(6.0m, result.AverageKda); // (5+3+2+2)/(0+2) = 12/2
    }
}
