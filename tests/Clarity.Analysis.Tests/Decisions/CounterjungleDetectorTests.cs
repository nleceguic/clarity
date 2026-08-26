using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class CounterjungleDetectorTests
{
    [Fact]
    public void Detect_CrossingIntoEnemyHalfFollowedByJungleClear_ReturnsCounterjungleCandidate()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 5),
            Frame(120_000, 11000, 10500, jungleMinionsKilled: 5), // crosses into enemy half
            Frame(180_000, 11000, 10500, jungleMinionsKilled: 8)); // clears a camp shortly after
        var timeline = Timeline([jungler], []);

        var results = CounterjungleDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Counterjungle, candidate.Type);
        Assert.Equal(120_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_CrossingWithNoResourceEvidence_IsOrdinaryMovementNotCounterjungle()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 5),
            Frame(120_000, 11000, 10500, jungleMinionsKilled: 5), // crosses, but no camp taken
            Frame(180_000, 11000, 10500, jungleMinionsKilled: 5));
        var timeline = Timeline([jungler], []);

        var results = CounterjungleDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_ResourceEvidenceFarInTheFuture_IsNotAttributedToThisCrossing()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 5),
            Frame(120_000, 11000, 10500, jungleMinionsKilled: 5),
            Frame(900_000, 11000, 10500, jungleMinionsKilled: 30)); // clear happened many minutes later, unrelated
        var timeline = Timeline([jungler], []);

        var results = CounterjungleDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_NonJungleObserver_NeverReturnsCounterjungleCandidates()
    {
        var midLaner = Series(
            1, 100, "MIDDLE", "Ahri",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 0),
            Frame(120_000, 11000, 10500, jungleMinionsKilled: 3));
        var timeline = Timeline([midLaner], []);

        var results = CounterjungleDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
