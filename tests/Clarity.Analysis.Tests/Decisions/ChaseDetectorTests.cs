using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class ChaseDetectorTests
{
    [Fact]
    public void Detect_ObserverClosesDistanceOnSurvivorAcrossTwoFrames_ReturnsChaseCandidate()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(600_000, 5000, 5000),
            Frame(660_000, 5450, 5000),
            Frame(720_000, 5820, 5000));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var survivor = Series(
            8, 200, "BOTTOM", "Jinx",
            Frame(600_000, 5300, 5000),
            Frame(660_000, 5600, 5000),
            Frame(720_000, 5900, 5000));
        var timeline = Timeline([jungler, victim, survivor], [Kill(600_000, killerId: 1, victimId: 7)]);

        var results = ChaseDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.Chase, candidate.Type);
        Assert.Equal(8, candidate.RelatedEnemyParticipantId);
        Assert.Equal(720_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_SurvivorEscapesFasterThanObserverCloses_IsNotChase()
    {
        var jungler = Series(
            1, 100, "JUNGLE", "Viego",
            Frame(600_000, 5000, 5000),
            Frame(660_000, 5100, 5000),
            Frame(720_000, 5150, 5000));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var survivor = Series(
            8, 200, "BOTTOM", "Jinx",
            Frame(600_000, 5300, 5000),
            Frame(660_000, 5700, 5000),
            Frame(720_000, 6200, 5000)); // fleeing away faster than the observer closes

        var timeline = Timeline([jungler, victim, survivor], [Kill(600_000, killerId: 1, victimId: 7)]);

        var results = ChaseDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_NoSurvivorNearTheKill_IsNotChase()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000), Frame(660_000, 5000, 5000), Frame(720_000, 5000, 5000));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var farEnemy = Series(8, 200, "BOTTOM", "Jinx", Frame(600_000, 13000, 13000), Frame(660_000, 13000, 13000), Frame(720_000, 13000, 13000));
        var timeline = Timeline([jungler, victim, farEnemy], [Kill(600_000, killerId: 1, victimId: 7)]);

        var results = ChaseDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_NotEnoughSubsequentFrames_IsNotChase()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000), Frame(660_000, 5450, 5000));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var survivor = Series(8, 200, "BOTTOM", "Jinx", Frame(600_000, 5300, 5000), Frame(660_000, 5600, 5000));
        var timeline = Timeline([jungler, victim, survivor], [Kill(600_000, killerId: 1, victimId: 7)]);

        var results = ChaseDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
