using System.Text.Json;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Json;
using Clarity.Analysis.Knowledge.Models;

namespace Clarity.Analysis.FixtureTests.Knowledge;

/// <summary>Persisting knowledge at decision timestamps must not change what is stored at frame boundaries.</summary>
public sealed class KnowledgeStateRowsTests
{
    private const long QueryTimestamp = 1218000;
    private const int ObserverParticipantId = 1;

    private static Analysis.GameState.Models.ReconstructedTimeline LoadWorkedExample()
    {
        string Load(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Knowledge", "Fixtures", name));
        return new GameStateReconstructor().Reconstruct(Load("timeline.json"), Load("match.json"));
    }

    [Fact]
    public void QueryTimestamps_AddingDecisionTimestamps_LeavesFrameRowsUnchanged()
    {
        var timeline = LoadWorkedExample();
        var engine = new PlayerKnowledgeEngine();
        var observer = timeline.ParticipantFrameSeries.Single(s => s.ParticipantId == ObserverParticipantId);
        var frameTimestamps = observer.Frames.Select(f => f.Timestamp).ToHashSet();

        var frameOnly = engine.DeriveKnowledgeStates(timeline, ObserverParticipantId);
        var withDecisions = engine.DeriveKnowledgeStates(
            timeline, ObserverParticipantId, KnowledgeStateRows.QueryTimestamps(observer, [QueryTimestamp]));

        string Canonical(IEnumerable<KnowledgeObservation> items) => JsonSerializer.Serialize(
            items.OrderBy(o => o.Timestamp).ThenBy(o => o.Subject, StringComparer.Ordinal), KnowledgeJsonOptions.Default);

        Assert.DoesNotContain(QueryTimestamp, frameTimestamps);
        Assert.Equal(Canonical(frameOnly), Canonical(withDecisions.Where(o => frameTimestamps.Contains(o.Timestamp))));
        Assert.Contains(withDecisions, o => o.Timestamp == QueryTimestamp);
    }

    [Fact]
    public void ToEntity_KeepsStateSourceConfidenceAndDetails()
    {
        var timeline = LoadWorkedExample();
        var participantGuid = Guid.NewGuid();
        var observation = new PlayerKnowledgeEngine()
            .DeriveKnowledgeStates(timeline, ObserverParticipantId, [QueryTimestamp])
            .Single(o => o.Subject == PlayerKnowledgeEngine.EnemyJunglerPositionSubject);

        var row = KnowledgeStateRows.ToEntity(observation, participantGuid);

        Assert.Equal(participantGuid, row.ParticipantId);
        Assert.Equal((int)QueryTimestamp, row.TimestampMs);
        Assert.Equal(observation.Subject, row.Subject);
        Assert.Equal(observation.Observation.State, row.State);
        Assert.Equal(observation.Observation.Source, row.Source);
        Assert.Equal(observation.Observation.Confidence, row.Confidence);
        Assert.Equal(PlayerKnowledgeEngine.CurrentEngineVersion, row.EngineVersion);
        Assert.Equal("""{"region":"TOP_LANE","lastSeenTimestamp":1200000,"secondsAgo":18}""", row.ValueJson);
    }
}
