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

    [Fact]
    public void Detect_ObserverRetaliates_IsTaggedAsKillEvidenceWithFullDetectionConfidence()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7050, 7050));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [Kill(610_000, killerId: 6, victimId: 2, x: 7100, y: 7100), Kill(630_000, killerId: 1, victimId: 7, x: 7100, y: 7100)]);

        var candidate = Assert.Single(CountergankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(CountergankDetector.KillEvidence, candidate.Details!["countergankEvidence"]);
        Assert.Equal(1.00m, candidate.DetectionConfidence);
    }

    [Fact]
    public void Detect_ObserverAnswersTheEngagementAndDies_ReportsCountergankNotGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7050, 7050));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [
                Kill(610_000, killerId: 6, victimId: 2, x: 7100, y: 7100), // enemy jungler kills the ally
                Kill(630_000, killerId: 7, victimId: 1, x: 7200, y: 7200, 6), // the observer arrives and dies
            ]);

        var candidate = Assert.Single(CountergankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(600_000, candidate.TimestampMs);
        Assert.Equal(CountergankDetector.ObserverDeathEvidence, candidate.Details!["countergankEvidence"]);
        Assert.Equal(CountergankDetector.ObserverDeathDetectionConfidence, candidate.DetectionConfidence);
        Assert.Equal(6, candidate.RelatedEnemyParticipantId);
        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverDeathWithStaleLastFrame_IsNotCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(540_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(540_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(540_000, 7100, 7100));
        var timeline = Timeline(
            [jungler, ally, enemyJungler],
            [Kill(610_000, killerId: 6, victimId: 2, x: 7100, y: 7100), Kill(630_000, killerId: 6, victimId: 1, x: 7200, y: 7200)]);

        Assert.Empty(CountergankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverArrivesAndFightsWithoutAnyKill_ReportsPresenceCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego",
            Frame(600_000, 3800, 7900, damageToChampions: 1000), Frame(660_000, 7300, 7300, damageToChampions: 1400));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000), Frame(660_000, 6000, 6000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100), Frame(660_000, 7600, 7600));
        var timeline = Timeline([jungler, ally, enemyJungler], [Kill(620_000, killerId: 6, victimId: 2, x: 7100, y: 7100)]);

        var candidate = Assert.Single(CountergankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(660_000, candidate.TimestampMs);
        Assert.Equal(CountergankDetector.PresenceEvidence, candidate.Details!["countergankEvidence"]);
        Assert.Equal(CountergankDetector.PresenceDetectionConfidence, candidate.DetectionConfidence);
        Assert.Null(candidate.Details!["killEventTimestamp"]);
        Assert.Equal(6, candidate.RelatedEnemyParticipantId);
    }

    [Theory]
    [InlineData(1000, 1050)] // no champion damage: walked past
    [InlineData(null, 1400)] // damage unknown: never assumed
    public void Detect_ArrivalWithoutEvidenceOfFighting_IsNotCountergank(int? damageBefore, int? damageAfter)
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego",
            Frame(600_000, 3800, 7900, damageToChampions: damageBefore), Frame(660_000, 7300, 7300, damageToChampions: damageAfter));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var timeline = Timeline([jungler, ally, enemyJungler], [Kill(620_000, killerId: 6, victimId: 2, x: 7100, y: 7100)]);

        Assert.Empty(CountergankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverWasAlreadyInTheFightWhenTheAllyDied_IsNotAPresenceCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego",
            Frame(600_000, 7200, 7200, damageToChampions: 1000), Frame(660_000, 7300, 7300, damageToChampions: 1400));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var timeline = Timeline([jungler, ally, enemyJungler], [Kill(620_000, killerId: 6, victimId: 2, x: 7100, y: 7100)]);

        Assert.Empty(CountergankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_RetaliationAndArrivalInTheSameEngagement_ReportOneCountergank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego",
            Frame(600_000, 3800, 7900, damageToChampions: 1000), Frame(660_000, 7300, 7300, damageToChampions: 1400));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(660_000, 7200, 7200));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [Kill(620_000, killerId: 6, victimId: 2, x: 7100, y: 7100), Kill(662_000, killerId: 1, victimId: 7, x: 7200, y: 7200)]);

        var candidate = Assert.Single(CountergankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(CountergankDetector.KillEvidence, candidate.Details!["countergankEvidence"]);
    }
}
