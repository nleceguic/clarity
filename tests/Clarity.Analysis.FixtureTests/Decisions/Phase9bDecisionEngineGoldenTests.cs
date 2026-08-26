using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Decisions.Json;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.FixtureTests.Decisions;

/// <summary>
/// Golden-output test for the Phase 9b decision types (countergank, counterjungle, dive, chase,
/// rotation/pathing, tempo decision, conversion-of-advantage) against a dedicated fixture — kept
/// separate from Phase 9a's <see cref="DecisionEngineGoldenTests"/> fixture/golden pair so that file
/// is never touched by this phase's work. Follows the identical Phase 7/8/9a pattern: capture real
/// engine output once, hand-verify against the raw fixture, commit as golden JSON, assert semantic
/// equality on every subsequent run.
/// </summary>
public sealed class Phase9bDecisionEngineGoldenTests
{
    private sealed record DecisionReportEntry(
        string Type, long TimestampMs, string ActionDescription, int? RelatedEnemyParticipantId,
        decimal ObservableScore, decimal TrueStateScore, decimal Confidence, string Quality, int AlternativeCount);

    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Decisions", .. relativeParts]));

    private static IReadOnlyList<DecisionReportEntry> RunPipeline()
    {
        var matchJson = LoadFile("Fixtures", "match-9b.json");
        var timelineJson = LoadFile("Fixtures", "timeline-9b.json");
        var timeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var detector = new DecisionPointDetector();
        var scorer = new DecisionScorer();
        var classifier = new DecisionQualityClassifier();
        var knowledgeEngine = new PlayerKnowledgeEngine();

        var candidates = detector.DetectDecisionPoints(timeline, participantId: 1, []);
        var knowledge = knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, candidates.Select(c => c.TimestampMs).Distinct().ToList());

        return candidates.Select(candidate =>
        {
            var score = scorer.ScoreDecision(timeline, 1, candidate, knowledge);
            var quality = classifier.Classify(score.ObservableScore, score.Confidence);
            return new DecisionReportEntry(
                candidate.Type.ToString(), candidate.TimestampMs, candidate.ActionDescription, candidate.RelatedEnemyParticipantId,
                score.ObservableScore.Value, score.TrueStateScore.Value, score.Confidence.Value,
                quality.Level.ToString(), score.Alternatives.Count);
        }).ToList();
    }

    [Fact]
    public void RunPipeline_Phase9bFixtureMatch_MatchesGoldenOutput()
    {
        var report = RunPipeline();

        var actualJson = JsonSerializer.Serialize(report, DecisionsJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "decision-report-9b.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            "Phase 9b Decision Engine output no longer matches the golden fixture. If this is an " +
            "intentional detection/scoring rule change, regenerate the golden file per the Phase 9b " +
            $"completion notes — do not edit it by hand.\n\nActual:\n{actualJson}");
    }

    [Fact]
    public void RunPipeline_Phase9bFixtureMatch_DetectsAtLeastOneOfEachNewDecisionType()
    {
        var report = RunPipeline();
        var typesPresent = report.Select(r => r.Type).ToHashSet();

        foreach (var expected in new[]
        {
            DecisionPointType.Countergank, DecisionPointType.Counterjungle, DecisionPointType.Dive,
            DecisionPointType.Chase, DecisionPointType.RotationPathing, DecisionPointType.TempoDecision,
            DecisionPointType.ConversionOfAdvantage,
        })
        {
            Assert.Contains(expected.ToString(), typesPresent);
        }
    }
}
