using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Decisions.Json;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.FixtureTests.Decisions;

/// <summary>
/// Golden-output test for the Phase 9a MVP subset (gank, invade, objective contest, recall, reset)
/// against one fixture match containing an instance of each — follows the Phase 7/8 pattern
/// (GameState/README.md): capture real engine output once, hand-verify against the raw fixture,
/// commit as golden JSON, assert semantic equality on every subsequent run.
/// </summary>
public sealed class DecisionEngineGoldenTests
{
    private sealed record DecisionReportEntry(
        string Type, long TimestampMs, string ActionDescription,
        decimal ObservableScore, decimal TrueStateScore, decimal Confidence,
        string Quality, int AlternativeCount);

    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Decisions", .. relativeParts]));

    [Fact]
    public void RunPipeline_FixtureMatch_MatchesGoldenOutput()
    {
        var matchJson = LoadFile("Fixtures", "match.json");
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var timeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var detector = new DecisionPointDetector();
        var scorer = new DecisionScorer();
        var classifier = new DecisionQualityClassifier();
        var knowledgeEngine = new PlayerKnowledgeEngine();

        var candidates = detector.DetectDecisionPoints(timeline, participantId: 1, []);
        var knowledge = knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, candidates.Select(c => c.TimestampMs).Distinct().ToList());

        var report = candidates.Select(candidate =>
        {
            var score = scorer.ScoreDecision(timeline, 1, candidate, knowledge);
            var quality = classifier.Classify(score.ObservableScore, score.Confidence);
            return new DecisionReportEntry(
                candidate.Type.ToString(), candidate.TimestampMs, candidate.ActionDescription,
                score.ObservableScore.Value, score.TrueStateScore.Value, score.Confidence.Value,
                quality.Level.ToString(), score.Alternatives.Count);
        }).ToList();

        var actualJson = JsonSerializer.Serialize(report, DecisionsJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "decision-report.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            "Decision Engine output no longer matches the golden fixture. If this is an intentional " +
            "detection/scoring rule change, regenerate the golden file per the Phase 9a completion " +
            $"notes — do not edit it by hand.\n\nActual:\n{actualJson}");
    }

    [Fact]
    public void RunPipeline_FixtureMatch_DetectsExactlyOneOfEachMvpDecisionType()
    {
        var matchJson = LoadFile("Fixtures", "match.json");
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var timeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var candidates = new DecisionPointDetector().DetectDecisionPoints(timeline, participantId: 1, []);

        var typeCounts = candidates.GroupBy(c => c.Type).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(1, typeCounts.GetValueOrDefault(Domain.Enums.DecisionPointType.Gank));
        Assert.Equal(1, typeCounts.GetValueOrDefault(Domain.Enums.DecisionPointType.Invade));
        Assert.Equal(1, typeCounts.GetValueOrDefault(Domain.Enums.DecisionPointType.ObjectiveContest));
        Assert.Equal(1, typeCounts.GetValueOrDefault(Domain.Enums.DecisionPointType.Recall));
        Assert.Equal(1, typeCounts.GetValueOrDefault(Domain.Enums.DecisionPointType.Reset));
    }
}
