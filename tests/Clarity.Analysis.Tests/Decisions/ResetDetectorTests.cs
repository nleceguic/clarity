using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class ResetDetectorTests
{
    [Fact]
    public void Detect_BaseVisitFollowingJungleClear_ReturnsResetCandidate()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(600_000, 1000, 1000, jungleMinionsKilled: 3),
            Frame(660_000, 1000, 1000, jungleMinionsKilled: 7));
        var timeline = Timeline([jungler], [Purchase(665_000, participantId: 1, itemId: 3020)]);

        var results = ResetDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Reset, candidate.Type);
        Assert.Equal(665_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_BaseVisitWithNoPrecedingClear_ReturnsNoResetCandidates()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(600_000, 1000, 1000, jungleMinionsKilled: 5),
            Frame(660_000, 1000, 1000, jungleMinionsKilled: 5));
        var timeline = Timeline([jungler], [Purchase(665_000, participantId: 1, itemId: 3020)]);

        var results = ResetDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_PurchaseForcedByDeath_IsNeverAReset()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(600_000, 1000, 1000, jungleMinionsKilled: 3),
            Frame(660_000, 1000, 1000, jungleMinionsKilled: 7));
        var timeline = Timeline(
            [jungler],
            [Kill(662_000, killerId: 6, victimId: 1), Purchase(665_000, participantId: 1, itemId: 3020)]);

        var results = ResetDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_NonJungleObserver_NeverReturnsResetCandidates()
    {
        var midLaner = Series(
            1, 100, "MIDDLE", "Ahri",
            Frame(600_000, 1000, 1000, jungleMinionsKilled: 0),
            Frame(660_000, 1000, 1000, jungleMinionsKilled: 0));
        var timeline = Timeline([midLaner], [Purchase(665_000, participantId: 1, itemId: 3020)]);

        var results = ResetDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
