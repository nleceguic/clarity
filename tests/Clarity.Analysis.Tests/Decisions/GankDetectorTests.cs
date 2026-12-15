using Clarity.Analysis.Decisions;
using Clarity.Analysis.GameState.Models;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class GankDetectorTests
{
    [Fact]
    public void Detect_JunglerKillsNearbyNonJungleEnemy_ReturnsGankCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, enemyMid], [Kill(650_000, killerId: 1, victimId: 6)]);

        var results = GankDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Gank, candidate.Type);
        Assert.Equal(600_000, candidate.TimestampMs);
        Assert.Equal(6, candidate.RelatedEnemyParticipantId);
    }

    [Fact]
    public void Detect_JunglerOnlyAssistsKill_StillReturnsGankCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 5050, 5050));
        var enemyMid = Series(6, 200, "MIDDLE", "Zed", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, ally, enemyMid], [Kill(650_000, killerId: 2, victimId: 6, assists: [1])]);

        var results = GankDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Gank, candidate.Type);
    }

    [Fact]
    public void Detect_AllyCount_CountsTeammatesNearTheTargetAtTheAnchorFrame_NotKillCredit()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var supportWithoutAssist = Series(2, 100, "UTILITY", "Thresh", Frame(600_000, 5200, 5200));
        var adcFarAwayButCredited = Series(3, 100, "BOTTOM", "Jinx", Frame(600_000, 12000, 1000));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 5100, 5100));
        var timeline = Timeline(
            [jungler, supportWithoutAssist, adcFarAwayButCredited, enemyMid],
            [Kill(650_000, killerId: 1, victimId: 6, assists: [3])]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(2, candidate.Details!["allyCount"]);
    }

    // Bot-lane scene shared by the inferred-gank tests: the observer walks from its jungle to the
    // enemy ADC at 10:00 (1000 units away, in the bot lane) and leaves again by 11:00.
    private static ParticipantFrameSeries BotJungler(int? damageBefore = 500, int? damageAfter = 800, long at = 600_000) => Series(
        1, 100, "JUNGLE", "Viego",
        Frame(at - 60_000, 8000, 4000, damageToChampions: damageBefore),
        Frame(at, 9200, 1800, damageToChampions: damageBefore),
        Frame(at + 60_000, 8000, 3500, damageToChampions: damageAfter));

    private static ParticipantFrameSeries EnemyAdc(long at = 600_000, int x = 10000, int y = 1200) =>
        Series(9, 200, "BOTTOM", "Jinx", Frame(at, x, y));

    [Fact]
    public void Detect_PresenceNextToLanerWithChampionDamageAndNoKill_ReportsGank()
    {
        var timeline = Timeline([BotJungler(), EnemyAdc()], []);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(DecisionPointType.Gank, candidate.Type);
        Assert.Equal(600_000, candidate.TimestampMs);
        Assert.Equal(9, candidate.RelatedEnemyParticipantId);
        Assert.Equal(GankDetector.PresenceEvidence, candidate.Details!["gankEvidence"]);
        Assert.Equal(GankDetector.PresenceDetectionConfidence, candidate.DetectionConfidence);
    }

    [Fact]
    public void Detect_PresenceWithoutChampionDamage_DoesNotReportGank()
    {
        var timeline = Timeline([BotJungler(damageBefore: 500, damageAfter: 500), EnemyAdc()], []);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_PresenceWithUnknownDamage_DoesNotReportGank()
    {
        var timeline = Timeline([BotJungler(damageBefore: null, damageAfter: null), EnemyAdc()], []);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_PresenceNextToLanerOutsideAnyLane_DoesNotReportGank()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(540_000, 6000, 6000, damageToChampions: 500),
            Frame(600_000, 7800, 4600, damageToChampions: 500),
            Frame(660_000, 6000, 6000, damageToChampions: 800));
        var timeline = Timeline([jungler, EnemyAdc(x: 7800, y: 4000)], []); // ADC in the jungle, not in lane

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Theory]
    [InlineData(120_000)]   // before 3:00: leash and first clear
    [InlineData(1_260_000)] // after 20:00: lanes have dissolved
    public void Detect_PresenceOutsideTheEligibleWindow_DoesNotReportGank(long at)
    {
        var timeline = Timeline([BotJungler(at: at), EnemyAdc(at: at)], []);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_PresenceWhereAnAllyKillsTheLanerWithoutObserverCredit_StillReportsGank()
    {
        var adcAlly = Series(4, 100, "BOTTOM", "Ashe", Frame(600_000, 9800, 1500));
        var timeline = Timeline(
            [BotJungler(), adcAlly, EnemyAdc()],
            [Kill(630_000, killerId: 4, victimId: 9, x: 10000, y: 1200)]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(GankDetector.PresenceEvidence, candidate.Details!["gankEvidence"]);
        Assert.Equal(2, candidate.Details!["allyCount"]);
    }

    [Fact]
    public void Detect_ConsecutivePresenceFrames_ReportOneGank()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(540_000, 8000, 4000, damageToChampions: 500),
            Frame(600_000, 9200, 1800, damageToChampions: 500),
            Frame(660_000, 9300, 1700, damageToChampions: 800),
            Frame(720_000, 8000, 3500, damageToChampions: 900));
        var adc = Series(9, 200, "BOTTOM", "Jinx", Frame(600_000, 10000, 1200), Frame(660_000, 10000, 1200));
        var timeline = Timeline([jungler, adc], []);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(600_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_PresenceShortlyAfterAKillAnchoredGankInTheSameSpot_IsNotReportedTwice()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(540_000, 9200, 1800, damageToChampions: 300),
            Frame(600_000, 9200, 1800, damageToChampions: 500),
            Frame(660_000, 8000, 3500, damageToChampions: 800));
        var adc = Series(9, 200, "BOTTOM", "Jinx", Frame(540_000, 10000, 1200), Frame(600_000, 10000, 1200));
        var timeline = Timeline([jungler, adc], [Kill(560_000, killerId: 1, victimId: 9, x: 10000, y: 1200)]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(GankDetector.KillEvidence, candidate.Details!["gankEvidence"]);
    }

    [Fact]
    public void Detect_ObserverDiesToLanerInLane_ReportsGankAnchoredAtTheFrameBefore()
    {
        var timeline = Timeline([BotJungler(), EnemyAdc()], [Kill(630_000, killerId: 9, victimId: 1, x: 9800, y: 1300)]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(600_000, candidate.TimestampMs);
        Assert.Equal(9, candidate.RelatedEnemyParticipantId);
        Assert.Equal(GankDetector.ObserverDeathEvidence, candidate.Details!["gankEvidence"]);
        Assert.Equal(GankDetector.ObserverDeathDetectionConfidence, candidate.DetectionConfidence);
    }

    [Fact]
    public void Detect_ObserverDiesToEnemyJunglerAlone_DoesNotReportGank()
    {
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 9500, 1600));
        var timeline = Timeline(
            [BotJungler(damageAfter: 500), enemyJungler, EnemyAdc()],
            [Kill(630_000, killerId: 6, victimId: 1, x: 9800, y: 1300)]);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverDiesOutsideAnyLane_DoesNotReportGank()
    {
        var timeline = Timeline(
            [BotJungler(damageAfter: 500), EnemyAdc()],
            [Kill(630_000, killerId: 9, victimId: 1, x: 7800, y: 4000)]);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverDeathWithStaleLastFrame_DoesNotReportGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 9200, 1800));
        var timeline = Timeline(
            [jungler, EnemyAdc()],
            [Kill(700_000, killerId: 9, victimId: 1, x: 9800, y: 1300)]); // last known position is 100s old

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_ObserverDeathTradedForAKill_IsReportedOnlyAsTheKillAnchoredGank()
    {
        var timeline = Timeline(
            [BotJungler(), EnemyAdc()],
            [
                Kill(625_000, killerId: 1, victimId: 9, x: 9900, y: 1250),
                Kill(632_000, killerId: 9, victimId: 1, x: 9800, y: 1300),
            ]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(GankDetector.KillEvidence, candidate.Details!["gankEvidence"]);
    }

    [Fact]
    public void Detect_AllyLanerDiesToEnemyLanersWithObserverAlongside_ReportsGank()
    {
        var adcAlly = Series(4, 100, "BOTTOM", "Ashe", Frame(600_000, 9800, 1500));
        var timeline = Timeline(
            [BotJungler(damageAfter: 500), adcAlly, EnemyAdc()],
            [Kill(630_000, killerId: 9, victimId: 4, x: 9900, y: 1400)]);

        var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));

        Assert.Equal(600_000, candidate.TimestampMs);
        Assert.Equal(9, candidate.RelatedEnemyParticipantId);
        Assert.Equal(GankDetector.AllyDeathEvidence, candidate.Details!["gankEvidence"]);
        Assert.Equal(GankDetector.AllyDeathDetectionConfidence, candidate.DetectionConfidence);
    }

    [Fact]
    public void Detect_AllyLanerDiesWithEnemyJunglerInvolved_DoesNotReportGank()
    {
        var adcAlly = Series(4, 100, "BOTTOM", "Ashe", Frame(600_000, 9800, 1500));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 10200, 1300));
        var timeline = Timeline(
            [BotJungler(), adcAlly, enemyJungler, EnemyAdc()], // champion damage rises: the enemy's gank, not a presence gank
            [Kill(630_000, killerId: 9, victimId: 4, x: 9900, y: 1400, assists: [6])]);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_AllyLanerDiesWhileObserverIsFarAway_DoesNotReportGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 4000, 9000, damageToChampions: 0));
        var adcAlly = Series(4, 100, "BOTTOM", "Ashe", Frame(600_000, 9800, 1500));
        var timeline = Timeline(
            [jungler, adcAlly, EnemyAdc()],
            [Kill(630_000, killerId: 9, victimId: 4, x: 9900, y: 1400)]);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_AllyLanerDiesDuringADragonFight_DoesNotReportGank()
    {
        var adcAlly = Series(4, 100, "BOTTOM", "Ashe", Frame(600_000, 9800, 1500));
        var timeline = Timeline(
            [BotJungler(damageAfter: 500), adcAlly, EnemyAdc()],
            [
                Kill(630_000, killerId: 9, victimId: 4, x: 9900, y: 2400),
                Monster(650_000, killerId: 9, killerTeamId: 200, monsterType: "DRAGON", x: 9866, y: 4414),
            ]);

        Assert.Empty(GankDetector.Detect(timeline, participantId: 1));
    }

    [Fact]
    public void Detect_JunglerFarFromKillPosition_DoesNotReportGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 0, 0));
        var enemyMid = Series(6, 200, "MIDDLE", "Ahri", Frame(600_000, 12000, 12000));
        var timeline = Timeline([jungler, enemyMid], [Kill(650_000, killerId: 1, victimId: 6)]);

        var results = GankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_VictimIsEnemyJungler_DoesNotReportGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 5100, 5100));
        var timeline = Timeline([jungler, enemyJungler], [Kill(650_000, killerId: 1, victimId: 6)]);

        var results = GankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_ObserverIsNotJungleRole_ReturnsNoCandidates()
    {
        var midLaner = Series(1, 100, "MIDDLE", "Ahri", Frame(600_000, 5000, 5000));
        var enemyMid = Series(6, 200, "MIDDLE", "Zed", Frame(600_000, 5100, 5100));
        var timeline = Timeline([midLaner, enemyMid], [Kill(650_000, killerId: 1, victimId: 6)]);

        var results = GankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    /// <summary>
    /// Mutual-exclusion regression (Phase 9b requirement): a kill that carries evidence of a
    /// preceding enemy-jungler-involved engagement against the observer's team must be classified as
    /// Countergank only, never also as Gank — verified here at the GankDetector level directly, not
    /// only implicitly via the golden fixture's shape.
    /// </summary>
    [Fact]
    public void Detect_KillAlsoSatisfiesCountergankPattern_IsExcludedFromGank()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 7500, 7500));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 7000, 7000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(600_000, 7100, 7100));
        var enemyMid = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7050, 7050));
        var timeline = Timeline(
            [jungler, ally, enemyJungler, enemyMid],
            [
                Kill(610_000, killerId: 6, victimId: 2, x: 7100, y: 7100), // enemy jungler engages an ally — initiating kill
                Kill(630_000, killerId: 1, victimId: 7, x: 7100, y: 7100), // observer retaliates nearby, within the response window
            ]);

        var gankResults = GankDetector.Detect(timeline, participantId: 1);
        var countergankResults = CountergankDetector.Detect(timeline, participantId: 1);

        Assert.Empty(gankResults);
        Assert.Single(countergankResults);
    }
}
