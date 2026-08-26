using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class InvadeDetectorTests
{
    [Fact]
    public void Detect_BlueSideJunglerCrossesIntoRedHalfEarly_ReturnsInvadeCandidate()
    {
        // Team 100 (blue) home half is X + Y < MapMidpointSum (14870); this frame is well over it.
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(90_000, 10000, 10000));
        var timeline = Timeline([jungler], []);

        var results = InvadeDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Invade, candidate.Type);
        Assert.Equal(90_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_JunglerStaysInOwnHalf_ReturnsNoCandidates()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(90_000, 3000, 3000));
        var timeline = Timeline([jungler], []);

        var results = InvadeDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_CrossingAfterInvadeWindow_ReturnsNoCandidates()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(400_000, 10000, 10000));
        var timeline = Timeline([jungler], []);

        var results = InvadeDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_JunglerRemainsInEnemyHalfAcrossFrames_ReportsOnlyTheEntryFrame()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000),
            Frame(90_000, 10000, 10000),
            Frame(120_000, 10500, 10500));
        var timeline = Timeline([jungler], []);

        var results = InvadeDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(90_000, candidate.TimestampMs);
    }

    /// <summary>
    /// Mutual-exclusion regression (Phase 9b requirement): a crossing that carries direct resource-
    /// taking evidence must be classified as Counterjungle only, never also as Invade — verified here
    /// at the InvadeDetector level directly, not only implicitly via the golden fixture's shape.
    /// </summary>
    [Fact]
    public void Detect_CrossingAlsoSatisfiesCounterjunglePattern_IsExcludedFromInvade()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(60_000, 3000, 3000, jungleMinionsKilled: 0),
            Frame(90_000, 10000, 10000, jungleMinionsKilled: 0), // crosses into enemy half, within the invade window
            Frame(150_000, 10000, 10000, jungleMinionsKilled: 4)); // clears a camp shortly after
        var timeline = Timeline([jungler], []);

        var invadeResults = InvadeDetector.Detect(timeline, participantId: 1);
        var counterjungleResults = CounterjungleDetector.Detect(timeline, participantId: 1);

        Assert.Empty(invadeResults);
        Assert.Single(counterjungleResults);
    }
}
