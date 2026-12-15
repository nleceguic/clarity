using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Decisions.Json;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.FixtureTests.Decisions;

/// <summary>
/// Golden output for the gank rules that do not need a kill the jungler took part in, against a
/// dedicated fixture (<c>match-gank.json</c>, <c>timeline-gank.json</c>) holding one instance of each
/// gank evidence kind plus two traps:
/// - 4:00 presence next to Malphite in top lane, champion damage 0 -> 250 (Presence).
/// - 7:00 next to Jinx in bot lane, Viego dies to her at 7:20 (ObserverDeath).
/// - 10:00 next to Zed in mid lane, Ahri dies to him at 10:30 (AllyDeath).
/// - 13:00 next to Jinx in bot lane, Viego kills her at 13:20 (Kill).
/// - 16:00 next to Jinx on the way to dragon, taken by Viego at 16:30: not a gank.
/// - 18:00 next to Zed in mid lane with no champion damage: not a gank.
/// Same pattern as <see cref="Phase9bDecisionEngineGoldenTests"/>: capture once, hand-verify against
/// the raw fixture, assert semantic equality on every run.
/// </summary>
public sealed class GankDecisionEngineGoldenTests
{
    private sealed record DecisionReportEntry(
        string Type, long TimestampMs, string ActionDescription, int? RelatedEnemyParticipantId, string? GankEvidence,
        decimal ObservableScore, decimal TrueStateScore, decimal InformationConfidence, decimal Confidence,
        string Quality, int AlternativeCount);

    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Decisions", .. relativeParts]));

    private static IReadOnlyList<DecisionReportEntry> RunPipeline()
    {
        var timeline = new GameStateReconstructor().Reconstruct(
            LoadFile("Fixtures", "timeline-gank.json"), LoadFile("Fixtures", "match-gank.json"));

        var scorer = new DecisionScorer();
        var classifier = new DecisionQualityClassifier();
        var candidates = new DecisionPointDetector().DetectDecisionPoints(timeline, participantId: 1, []);
        var knowledge = new PlayerKnowledgeEngine().DeriveKnowledgeStates(
            timeline, participantId: 1, candidates.Select(c => c.TimestampMs).Distinct().ToList());

        return candidates.Select(candidate =>
        {
            var score = scorer.ScoreDecision(timeline, 1, candidate, knowledge);
            var quality = classifier.Classify(score.ObservableScore, score.Confidence);
            var evidence = candidate.Details?.TryGetValue("gankEvidence", out var e) == true ? e as string : null;
            return new DecisionReportEntry(
                candidate.Type.ToString(), candidate.TimestampMs, candidate.ActionDescription, candidate.RelatedEnemyParticipantId,
                evidence, score.ObservableScore.Value, score.TrueStateScore.Value, score.InformationConfidence.Value,
                score.Confidence.Value, quality.Level.ToString(), score.Alternatives.Count);
        }).ToList();
    }

    [Fact]
    public void RunPipeline_GankFixtureMatch_MatchesGoldenOutput()
    {
        var actualJson = JsonSerializer.Serialize(RunPipeline(), DecisionsJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "decision-report-gank.golden.json");

        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(actualJson), JsonNode.Parse(goldenJson)),
            "Gank Decision Engine output no longer matches the golden fixture. If this is an intentional " +
            "detection/scoring rule change, regenerate and hand-verify the golden file — do not edit it by hand.\n\n" +
            $"Actual:\n{actualJson}");
    }

    [Fact]
    public void RunPipeline_GankFixtureMatch_ReportsEachEvidenceKindOnceAndNeitherTrap()
    {
        var ganks = RunPipeline().Where(r => r.Type == "Gank").ToList();

        Assert.Equal(
            [
                (240_000L, GankDetector.PresenceEvidence),
                (420_000L, GankDetector.ObserverDeathEvidence),
                (600_000L, GankDetector.AllyDeathEvidence),
                (780_000L, GankDetector.KillEvidence),
            ],
            ganks.Select(g => (g.TimestampMs, g.GankEvidence!)).ToList());
    }
}
