using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Json;

namespace Clarity.Analysis.FixtureTests.Knowledge;

/// <summary>
/// Reproduces the Spec §13.3 worked example: real state is "enemy jungler in river brush, flash
/// available, enemy ward active nearby" but the observer's derived knowledge state must be "enemy
/// jungler last seen top lane 18s ago, enemy flash UNKNOWN, enemy ward UNKNOWN." This is the
/// product's own headline example of what the Knowledge Engine exists to compute — see
/// docs/superpowers/plans/2026-08-25-player-knowledge-engine.md for the fixture's exact math.
/// </summary>
public sealed class PlayerKnowledgeEngineWorkedExampleTests
{
    private const long QueryTimestamp = 1218000;

    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Knowledge", .. relativeParts]));

    [Fact]
    public void DeriveKnowledgeStates_Spec13Point3WorkedExample_MatchesGoldenOutput()
    {
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var matchJson = LoadFile("Fixtures", "match.json");
        var reconstructedTimeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var engine = new PlayerKnowledgeEngine();
        var observations = engine.DeriveKnowledgeStates(reconstructedTimeline, participantId: 1, [QueryTimestamp]);

        var actualJson = JsonSerializer.Serialize(observations, KnowledgeJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "worked-example.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            "Knowledge Engine output no longer matches the Spec §13.3 worked-example golden fixture. " +
            "This is the product's headline example — do not regenerate this file to make a failing " +
            $"test pass without first confirming the mismatch isn't a real regression.\n\nActual:\n{actualJson}");
    }

    [Fact]
    public void DeriveKnowledgeStates_Spec13Point3WorkedExample_ProducesExpectedSemantics()
    {
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var matchJson = LoadFile("Fixtures", "match.json");
        var reconstructedTimeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var engine = new PlayerKnowledgeEngine();
        var observations = engine.DeriveKnowledgeStates(reconstructedTimeline, participantId: 1, [QueryTimestamp]);

        var junglerPosition = Assert.Single(
            observations, o => o.Subject == PlayerKnowledgeEngine.EnemyJunglerPositionSubject);
        Assert.Equal(Domain.Enums.KnowledgeState.LastKnown, junglerPosition.Observation.State);
        Assert.Equal("TOP_LANE", junglerPosition.Details?["region"]?.ToString());
        Assert.Equal("18", junglerPosition.Details?["secondsAgo"]?.ToString());

        var flash = Assert.Single(observations, o => o.Subject == "ENEMY_JUNGLER_FLASH");
        Assert.Equal(Domain.Enums.KnowledgeState.Unknown, flash.Observation.State);

        var ward = Assert.Single(observations, o => o.Subject == PlayerKnowledgeEngine.EnemyWardNearbySubject);
        Assert.Equal(Domain.Enums.KnowledgeState.Unknown, ward.Observation.State);
    }
}
