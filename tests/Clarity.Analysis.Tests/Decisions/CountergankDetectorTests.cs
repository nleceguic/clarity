using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class CountergankDetectorTests
{
    [Fact]
    public void Detect_EnemyJunglerEngagesThenObserverRetaliatesNearby_ReturnsCountergankCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000)); // ally who was engaged, still alive
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7050, 7050));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [
                Kill(610_000, killerId: 6, victimId: 2, x: 7100, y: 7100), // enemy jungler kills the ally — engagement
                Kill(630_000, killerId: 1, victimId: 7, x: 7100, y: 7100, assists: []), // observer retaliates, arrives nearby, within window
            ]);

        var results = CountergankDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Countergank, candidate.Type);
        Assert.Equal(7, candidate.RelatedEnemyParticipantId);
    }

    [Fact]
    public void Detect_UnpromptedKillWithNoPriorEnemyEngagement_IsNotCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7550, 7550));
        var timeline = Timeline([jungler, enemyMid], [Kill(650_000, killerId: 1, victimId: 7, x: 7550, y: 7550)]);

        var results = CountergankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_RetaliationOutsideResponseWindow_IsNotCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(700_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(700_000, 7100, 7100));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [
                Kill(600_000, killerId: 6, victimId: 2, x: 7100, y: 7100),
                Kill(700_000, killerId: 1, victimId: 7, x: 7100, y: 7100), // 100s later — beyond the 45s response window
            ]);

        var results = CountergankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_RetaliationVictimIsEnemyJungler_IsExcluded()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(610_000, 7100, 7100));
        var timeline = Timeline(
            [jungler, ally, enemyJungler],
            [
                Kill(600_000, killerId: 6, victimId: 2, x: 7100, y: 7100),
                Kill(610_000, killerId: 1, victimId: 6, x: 7100, y: 7100), // observer kills the enemy jungler — jungle-vs-jungle excluded
            ]);

        var results = CountergankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
