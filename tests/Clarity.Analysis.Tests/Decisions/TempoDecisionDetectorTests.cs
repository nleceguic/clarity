using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class TempoDecisionDetectorTests
{
    [Fact]
    public void Detect_ObjectiveSecuredElsewhere_ReturnsTempoDecisionCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 0, 0), Frame(660_000, 500, 500));
        var timeline = Timeline([jungler], [Monster(610_000, killerId: 2, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = TempoDecisionDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.TempoDecision, candidate.Type);
        Assert.Equal(660_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_ObserverWasNearTheObjective_IsCoveredByObjectiveContestNotTempo()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 9500, 4200), Frame(660_000, 9500, 4200));
        var timeline = Timeline([jungler], [Monster(610_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = TempoDecisionDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_NextFrameAlreadyClaimedByAnotherDecisionType_IsNotDuplicatedAsTempo()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 0, 0), Frame(660_000, 500, 500));
        var timeline = Timeline([jungler], [Monster(610_000, killerId: 2, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = TempoDecisionDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long> { 660_000 });

        Assert.Empty(results);
    }
}
