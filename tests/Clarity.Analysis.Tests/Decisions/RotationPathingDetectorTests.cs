using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class RotationPathingDetectorTests
{
    [Fact]
    public void Detect_LargePostLaningJump_ReturnsRotationCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(500_000, 3000, 3000), Frame(560_000, 12000, 3000));
        var timeline = Timeline([jungler], []);

        var results = RotationPathingDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.RotationPathing, candidate.Type);
        Assert.Equal(560_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_SmallMove_IsOrdinaryMovementNotRotation()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(500_000, 3000, 3000), Frame(560_000, 3500, 3200));
        var timeline = Timeline([jungler], []);

        var results = RotationPathingDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_LargeJumpBeforeEligibleTimestamp_IsNotRotation()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(60_000, 3000, 3000), Frame(120_000, 12000, 3000));
        var timeline = Timeline([jungler], []);

        var results = RotationPathingDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_DestinationAlreadyClaimedByAnotherDecisionType_IsNotDuplicatedAsRotation()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(500_000, 3000, 3000), Frame(560_000, 12000, 3000));
        var timeline = Timeline([jungler], []);

        var results = RotationPathingDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long> { 560_000 });

        Assert.Empty(results);
    }
}
