using Clarity.Analysis.Decisions;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Analysis.Knowledge;
using Clarity.Domain.ValueObjects;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

/// <summary>
/// The concrete implementation of Spec §14.3's core promise and Principle 1 (decision quality !=
/// outcome) — the single most safety-critical behavior in the product. Runs the real pipeline
/// (detector -> knowledge engine -> scorer -> classifier), not hand-constructed scores, so it
/// actually exercises the production code path end-to-end.
/// </summary>
public sealed class FalsePositiveRegressionTests
{
    private readonly DecisionScorer _scorer = new();
    private readonly DecisionQualityClassifier _classifier = new();
    private readonly PlayerKnowledgeEngine _knowledgeEngine = new();

    [Fact]
    public void GoodDecision_HighObservableProbability_ThatEndsInDeath_IsNeverBadOrCritical()
    {
        // Setup: a 2-person gank (ally assisting) onto an enemy mid laner. The observer's own
        // knowledge (via a real earlier sighting) places the enemy jungler LastKnown far away, in a
        // different region from this lane — everything the player could see said this was safe.
        // Real ground truth in this fixture agrees (the enemy jungler really was elsewhere), but the
        // gank still ends badly: the victim flashes away and kills the observer back — an outcome the
        // player had no way of knowing was coming (an unknowable enemy Flash, mirroring the Spec
        // §13.3 worked example). The classifier must not punish the player for this.
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 13000, 3000),   // near bottom lane, alongside the enemy jungler (a sighting)
            Frame(600_000, 7500, 7500));  // now at the gank location (river-ish coordinates)
        var ally = Series(3, 100, "MIDDLE", "Ahri", Frame(600_000, 7550, 7550));
        var victim = Series(6, 200, "MIDDLE", "Zed", Frame(600_000, 7600, 7600));
        var enemyJungler = Series(2, 200, "JUNGLE", "Lee Sin", Frame(60_000, 13100, 3100)); // only ever seen at 60s, far from the gank

        var timeline = Timeline(
            [jungler, ally, victim, enemyJungler],
            [
                Kill(650_000, killerId: 3, victimId: 6, assists: [1]), // the gank succeeds (2 allies involved)
                Kill(655_000, killerId: 6, victimId: 1), // ...but the victim flashes away and kills the jungler back
            ]);

        var candidates = GankDetector.Detect(timeline, participantId: 1);
        var candidate = Assert.Single(candidates);

        var knowledge = _knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, [candidate.TimestampMs]);
        var score = _scorer.ScoreDecision(timeline, participantId: 1, candidate, knowledge);
        var quality = _classifier.Classify(score.ObservableScore, score.Confidence);

        Assert.True(score.ObservableScore.Value >= 0.60m, $"expected a high observable score, got {score.ObservableScore.Value}");
        Assert.NotEqual(DecisionQualityLevel.Bad, quality.Level);
        Assert.NotEqual(DecisionQualityLevel.Critical, quality.Level);
    }

    [Fact]
    public void BadDecision_LowObservableProbability_ThatCoincidentallySucceeds_IsNeverExcellentOrGood()
    {
        // Setup: a solo gank (no ally involved) into a lane where the observer's OWN knowledge (a
        // real sighting moments earlier) placed the enemy jungler right there, in the same region —
        // committing anyway was a bad process. The gank happens to work out (the observer gets the
        // kill and survives), but a lucky outcome must not launder a bad decision into Excellent/Good.
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(540_000, 13000, 3000),  // right next to the enemy jungler...
            Frame(600_000, 13050, 3050)); // ...and still there 60s later, committing to the gank anyway
        var victim = Series(6, 200, "BOTTOM", "Jinx", Frame(600_000, 13100, 3100));
        var enemyJungler = Series(2, 200, "JUNGLE", "Lee Sin", Frame(540_000, 13020, 3020)); // last seen right here, same lane

        var timeline = Timeline(
            [jungler, victim, enemyJungler],
            [Kill(650_000, killerId: 1, victimId: 6)]); // solo kill, no assist — and it works out

        var candidates = GankDetector.Detect(timeline, participantId: 1);
        var candidate = Assert.Single(candidates);

        var knowledge = _knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, [candidate.TimestampMs]);
        var score = _scorer.ScoreDecision(timeline, participantId: 1, candidate, knowledge);
        var quality = _classifier.Classify(score.ObservableScore, score.Confidence);

        Assert.True(score.ObservableScore.Value < DecisionQualityClassifier.GoodThreshold, $"expected a low observable score, got {score.ObservableScore.Value}");
        Assert.NotEqual(DecisionQualityLevel.Excellent, quality.Level);
        Assert.NotEqual(DecisionQualityLevel.Good, quality.Level);
    }

    [Fact]
    public void GoodDecision_HighObservableCountergank_ThatEndsBadly_IsNeverBadOrCritical()
    {
        // Phase 9b, a different decision type from the gank scenario above: a 3-person countergank
        // (observer + two allies) punishing an enemy jungler's engagement, with the observer's own
        // knowledge (a real earlier sighting) placing that jungler LastKnown far away, in a different
        // region from the retaliation fight — everything the player could see said the numbers and
        // the map both favored intervening. Ground truth agrees the jungler really was elsewhere. The
        // retaliation still goes wrong (the enemy jungler had secretly flashed back in — hidden
        // information, same shape as Spec §13.3), but that outcome must never demote the classification.
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(60_000, 3000, 13000), Frame(600_000, 7500, 7500));
        var ally1 = Series(2, 100, "MIDDLE", "Ahri", Frame(60_000, 3000, 3000));
        var ally2 = Series(3, 100, "TOP", "Garen", Frame(60_000, 3000, 3000));
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(60_000, 3100, 13100)); // sighted alongside the observer, far from the retaliation
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 7500, 7500));

        var timeline = Timeline(
            [jungler, ally1, ally2, enemyJungler, victim],
            [
                Kill(600_000, killerId: 6, victimId: 2, x: 7500, y: 7500), // enemy jungler engages an ally — initiating kill
                Kill(620_000, killerId: 1, victimId: 7, x: 7500, y: 7500, assists: [2, 3]), // 3-person retaliation
                Kill(625_000, killerId: 6, victimId: 1, x: 7500, y: 7500), // ...the jungler was secretly back and kills the observer
            ]);

        var candidates = CountergankDetector.Detect(timeline, participantId: 1);
        var candidate = Assert.Single(candidates);

        var knowledge = _knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, [candidate.TimestampMs]);
        var score = _scorer.ScoreDecision(timeline, participantId: 1, candidate, knowledge);
        var quality = _classifier.Classify(score.ObservableScore, score.Confidence);

        Assert.True(score.ObservableScore.Value >= 0.60m, $"expected a high observable score, got {score.ObservableScore.Value}");
        Assert.NotEqual(DecisionQualityLevel.Bad, quality.Level);
        Assert.NotEqual(DecisionQualityLevel.Critical, quality.Level);
    }

    [Fact]
    public void BadDecision_LowObservableCounterjungle_ThatCoincidentallySucceeds_IsNeverExcellentOrGood()
    {
        // Phase 9b, another different decision type: a solo counterjungle crossing where the observer's
        // own knowledge (a real sighting moments earlier) placed the enemy jungler right there, in the
        // same region being invaded — going in anyway was a bad process regardless of what happens
        // next. The camp gets taken cleanly (the enemy jungler happened to leave right before), but a
        // lucky outcome must not launder this into Excellent/Good.
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(540_000, 10000, 3000),   // right next to the enemy jungler, still on the home side...
            Frame(600_000, 13050, 3050, jungleMinionsKilled: 20),   // ...crosses into enemy territory...
            Frame(660_000, 13050, 3050, jungleMinionsKilled: 24)); // ...and clears a camp there anyway
        var enemyJungler = Series(6, 200, "JUNGLE", "Lee Sin", Frame(540_000, 10050, 3050)); // last seen right here, same territory being invaded

        var timeline = Timeline([jungler, enemyJungler], []);

        var candidates = CounterjungleDetector.Detect(timeline, participantId: 1);
        var candidate = Assert.Single(candidates);

        var knowledge = _knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, [candidate.TimestampMs]);
        var score = _scorer.ScoreDecision(timeline, participantId: 1, candidate, knowledge);
        var quality = _classifier.Classify(score.ObservableScore, score.Confidence);

        Assert.True(score.ObservableScore.Value < DecisionQualityClassifier.GoodThreshold, $"expected a low observable score, got {score.ObservableScore.Value}");
        Assert.NotEqual(DecisionQualityLevel.Excellent, quality.Level);
        Assert.NotEqual(DecisionQualityLevel.Good, quality.Level);
    }

    [Fact]
    public void JunglerPathingPastALaneOnTheWayToAnObjective_IsNotAGank()
    {
        // The 9:00 frame catches the observer next to the enemy ADC in the bot lane, but it is walking
        // to dragon: it takes dragon at 9:40 and stands in the pit at 10:00. Champion damage rises (a
        // fight at the pit), so only the objective rule keeps this from being read as a gank.
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(480_000, 7000, 5000, damageToChampions: 200),
            Frame(540_000, 9200, 1800, damageToChampions: 200),
            Frame(600_000, 9800, 4300, damageToChampions: 600));
        var adc = Series(9, 200, "BOTTOM", "Jinx", Frame(540_000, 10000, 1200));
        var dragon = Monster(580_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9866, y: 4414);

        var withObjective = GankDetector.Detect(Timeline([jungler, adc], [dragon]), participantId: 1);
        var withoutObjective = GankDetector.Detect(Timeline([jungler, adc], []), participantId: 1);

        Assert.Empty(withObjective);
        Assert.Single(withoutObjective); // the same movement with no objective taken is a gank
    }

    [Theory]
    [InlineData("kill")]
    [InlineData("observer-death")]
    [InlineData("ally-death")]
    [InlineData("no-kill")]
    public void FailedGank_WithHighObservableProbability_ScoresExactlyLikeTheGankThatWorked(string outcome)
    {
        // Same setup as GoodDecision_HighObservableProbability_ThatEndsInDeath_IsNeverBadOrCritical:
        // a 2v1 onto the enemy mid laner while everything the observer could see placed the enemy
        // jungler far away in bot. Only what happened 30s later varies.
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 13000, 3000),
            Frame(540_000, 6000, 6000, damageToChampions: 300),
            Frame(600_000, 7500, 7500, damageToChampions: 300),
            Frame(660_000, 7000, 7000, damageToChampions: 600));
        var ally = Series(3, 100, "MIDDLE", "Ahri", Frame(600_000, 7550, 7550));
        var victim = Series(6, 200, "MIDDLE", "Zed", Frame(600_000, 7600, 7600));
        var enemyJungler = Series(2, 200, "JUNGLE", "Lee Sin", Frame(60_000, 13100, 3100));
        IReadOnlyList<NormalizedGameEvent> Events(string variant) => variant switch
        {
            "kill" => [Kill(630_000, killerId: 1, victimId: 6, x: 7600, y: 7600)],
            "observer-death" => [Kill(630_000, killerId: 6, victimId: 1, x: 7600, y: 7600)],
            "ally-death" => [Kill(630_000, killerId: 6, victimId: 3, x: 7600, y: 7600)],
            _ => [],
        };

        (Confidence Observable, Confidence TrueState, DecisionQualityLevel Level) Evaluate(string variant)
        {
            var timeline = Timeline([jungler, ally, victim, enemyJungler], Events(variant));
            var candidate = Assert.Single(GankDetector.Detect(timeline, participantId: 1));
            var knowledge = _knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, [candidate.TimestampMs]);
            var score = _scorer.ScoreDecision(timeline, participantId: 1, candidate, knowledge);
            return (score.ObservableScore, score.TrueStateScore, _classifier.Classify(score.ObservableScore, score.Confidence).Level);
        }

        var worked = Evaluate("kill");
        var actual = Evaluate(outcome);

        Assert.True(actual.Observable.Value >= DecisionQualityClassifier.HighObservableSuccessOverrideThreshold, $"expected a high observable score, got {actual.Observable.Value}");
        Assert.NotEqual(DecisionQualityLevel.Bad, actual.Level);
        Assert.NotEqual(DecisionQualityLevel.Critical, actual.Level);
        Assert.Equal(worked, actual);
    }
}
