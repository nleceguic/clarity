using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;

namespace Clarity.Analysis.FixtureTests.Knowledge;

/// <summary>
/// End-to-end mapping from Knowledge Engine output, through the persisted row shape
/// (<see cref="KnowledgeStateRows"/>), to the decision-point <see cref="KnowledgeSnapshot"/>, using the
/// Spec §13.3 worked-example fixture.
/// </summary>
public sealed class KnowledgeSnapshotFromEngineTests
{
    private const long QueryTimestamp = 1218000;
    private const int ObserverParticipantId = 1;

    private static ReconstructedTimeline LoadWorkedExample()
    {
        string Load(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Knowledge", "Fixtures", name));
        return new GameStateReconstructor().Reconstruct(Load("timeline.json"), Load("match.json"));
    }

    [Fact]
    public void WorkedExample_EngineRowsMapToSnapshot()
    {
        var timeline = LoadWorkedExample();
        var participantGuid = Guid.NewGuid();
        var observations = new PlayerKnowledgeEngine().DeriveKnowledgeStates(timeline, ObserverParticipantId, [QueryTimestamp]);
        var rows = observations.Select(o => KnowledgeStateRows.ToEntity(o, participantGuid)).ToList();

        var snapshot = KnowledgeSnapshotBuilder.Build(QueryTimestamp, rows);

        Assert.True(snapshot.IsAvailable);

        var jungler = Assert.IsType<JunglerKnowledge>(snapshot.EnemyJungler);
        Assert.Equal(KnowledgeState.LastKnown, jungler.State);
        Assert.Equal("TOP_LANE", jungler.LastSeenRegion);
        Assert.Equal(1200000, jungler.LastSeenTimestampMs);
        Assert.Equal(18, jungler.SecondsSinceLastSeen);
        Assert.Equal(rows.Single(r => r.Subject == KnowledgeSubjects.EnemyJunglerPosition).Id, jungler.ObservationId);

        Assert.Equal(["Flash", "Smite"], snapshot.EnemySummonerSpells.Select(s => s.Spell));
        Assert.All(snapshot.EnemySummonerSpells, s =>
        {
            Assert.Equal(KnowledgeState.Unknown, s.State);
            Assert.Null(s.SecondsUntilReady);
        });

        Assert.Equal(
            [KnowledgeSubjects.EnemyJunglerPosition, KnowledgeSubjects.EnemyWardNearby, "ENEMY_JUNGLER_FLASH", "ENEMY_JUNGLER_SMITE"],
            snapshot.Observations.Select(o => o.Subject));
        Assert.Equal(KnowledgeState.Unknown, snapshot.Observations[1].State);
        Assert.All(snapshot.Observations, o => Assert.Contains(rows, r => r.Id == o.Id));
    }
}
