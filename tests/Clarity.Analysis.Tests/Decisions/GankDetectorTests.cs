using Clarity.Analysis.Decisions;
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
