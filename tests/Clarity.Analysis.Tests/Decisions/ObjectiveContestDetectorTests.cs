using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class ObjectiveContestDetectorTests
{
    [Fact]
    public void Detect_ParticipantNearDragonWhenSecured_ReturnsObjectiveContestCandidate()
    {
        var observer = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 9000, 4000));
        var timeline = Timeline([observer], [Monster(610_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = ObjectiveContestDetector.Detect(timeline, participantId: 1);

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.ObjectiveContest, candidate.Type);
        Assert.Equal("DRAGON", candidate.MonsterType);
    }

    [Fact]
    public void Detect_ParticipantNearObjectiveEvenWhenEnemySecuresIt_StillReturnsCandidate()
    {
        var observer = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 9000, 4000));
        var timeline = Timeline([observer], [Monster(610_000, killerId: 6, killerTeamId: 200, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = ObjectiveContestDetector.Detect(timeline, participantId: 1);

        Assert.Single(results);
    }

    [Fact]
    public void Detect_ParticipantFarFromObjective_ReturnsNoCandidates()
    {
        var observer = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 0, 0));
        var timeline = Timeline([observer], [Monster(610_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200)]);

        var results = ObjectiveContestDetector.Detect(timeline, participantId: 1);

        Assert.Empty(results);
    }
}
