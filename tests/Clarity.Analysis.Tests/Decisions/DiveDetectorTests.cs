using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class DiveDetectorTests
{
    [Fact]
    public void Detect_MultiChampionKillCorrelatedWithFallenTower_ReturnsDiveCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 4000, 12000));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 4050, 12050));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 4100, 12100));
        var timeline = Timeline(
            [jungler, ally, victim],
            [
                Kill(650_000, killerId: 2, victimId: 7, x: 4100, y: 12100, assists: [1]),
                Tower(655_000, ownerTeamId: 200, killerId: 1, x: 4150, y: 12150),
            ]);

        var results = DiveDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Dive, candidate.Type);
        Assert.Equal(7, candidate.RelatedEnemyParticipantId);
    }

    [Fact]
    public void Detect_SoloKillNearAssumedTower_IsNotDive()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 4000, 12000));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 4100, 12100));
        var timeline = Timeline(
            [jungler, victim],
            [
                Kill(650_000, killerId: 1, victimId: 7, x: 4100, y: 12100),
                Tower(655_000, ownerTeamId: 200, killerId: 1, x: 4150, y: 12150),
            ]);

        var results = DiveDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_MultiChampionKillWithNoCorrelatedTower_IsNotDive()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 4000, 12000));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 4050, 12050));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 4100, 12100));
        var timeline = Timeline([jungler, ally, victim], [Kill(650_000, killerId: 2, victimId: 7, x: 4100, y: 12100, assists: [1])]);

        var results = DiveDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_TowerFallsWithNoCorrelatedKill_IsNotDive()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 4000, 12000));
        var timeline = Timeline([jungler], [Tower(650_000, ownerTeamId: 200, killerId: 1, x: 4100, y: 12100)]);

        var results = DiveDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
