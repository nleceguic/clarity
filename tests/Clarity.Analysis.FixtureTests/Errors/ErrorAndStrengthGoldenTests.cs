using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;

namespace Clarity.Analysis.FixtureTests.Errors;

/// <summary>
/// Golden-output test for the Error/Strength Engines (Spec §15/§16) — reuses the real, already-
/// verified Phase 9a and 9b fixture matches (<c>Decisions/Fixtures/*.json</c>) rather than authoring a
/// third fixture pair, running the full pipeline (detector -> knowledge -> scorer -> classifier ->
/// error/strength classifiers) over both and golden-capturing the result. This exercises the engines
/// against real, already-reconstructed Timeline data, not just hand-constructed unit scenarios.
/// </summary>
public sealed class ErrorAndStrengthGoldenTests
{
    private sealed record DecisionReportEntry(
        string Fixture, string DecisionType, long TimestampMs, string Quality,
        IReadOnlyList<string> ErrorCodes, IReadOnlyList<string> StrengthCategories);

    private sealed record JungleClearEntry(string Fixture, long TimestampMs, string Category);

    private static string LoadDecisionsFixture(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Decisions", .. relativeParts]));

    private static string LoadGoldenFile(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Errors", "Golden", fileName));

    private static (List<DecisionReportEntry> Decisions, List<JungleClearEntry> JungleClear) RunPipeline(
        string fixtureName, string matchFile, string timelineFile)
    {
        var matchJson = LoadDecisionsFixture("Fixtures", matchFile);
        var timelineJson = LoadDecisionsFixture("Fixtures", timelineFile);
        var timeline = new GameStateReconstructor().Reconstruct(timelineJson, matchJson);

        var detector = new DecisionPointDetector();
        var scorer = new DecisionScorer();
        var qualityClassifier = new DecisionQualityClassifier();
        var knowledgeEngine = new PlayerKnowledgeEngine();
        var errorClassifier = new ErrorClassifier();
        var strengthClassifier = new StrengthClassifier();

        var candidates = detector.DetectDecisionPoints(timeline, participantId: 1, []);
        var knowledge = knowledgeEngine.DeriveKnowledgeStates(timeline, participantId: 1, candidates.Select(c => c.TimestampMs).Distinct().ToList());

        var decisions = candidates.Select(candidate =>
        {
            var score = scorer.ScoreDecision(timeline, 1, candidate, knowledge);
            var quality = qualityClassifier.Classify(score.ObservableScore, score.Confidence);
            var errors = errorClassifier.Classify(timeline, 1, candidate, score, quality);
            var strengths = strengthClassifier.Classify(timeline, 1, candidate, score, quality);

            return new DecisionReportEntry(
                fixtureName, candidate.Type.ToString(), candidate.TimestampMs, quality.Level.ToString(),
                errors.Select(e => e.TaxonomyCode.ToString()).ToList(), strengths.Select(s => s.Category).ToList());
        }).ToList();

        // ClassifiedStrength carries no timestamp of its own (see IStrengthClassifier's doc comment);
        // re-derive the anchor timestamps directly from the frame series for a readable golden report.
        var jungleClear = ReDeriveJungleClearTimestamps(fixtureName, timeline);

        return (decisions, jungleClear);
    }

    private static List<JungleClearEntry> ReDeriveJungleClearTimestamps(
        string fixtureName, Analysis.GameState.Models.ReconstructedTimeline timeline)
    {
        var observer = timeline.ParticipantFrameSeries.Single(s => s.ParticipantId == 1);
        var ordered = observer.Frames.OrderBy(f => f.Timestamp).ToList();
        var entries = new List<JungleClearEntry>();

        for (var i = 1; i < ordered.Count; i++)
        {
            var windowMs = ordered[i].Timestamp - ordered[i - 1].Timestamp;
            var delta = ordered[i].JungleMinionsKilled - ordered[i - 1].JungleMinionsKilled;
            if (windowMs is > 0 and <= StrengthClassifier.EfficientClearMaxWindowMs && delta >= StrengthClassifier.EfficientClearMinCampDelta)
            {
                entries.Add(new JungleClearEntry(fixtureName, ordered[i].Timestamp, "EfficientJungleClear"));
            }
        }

        return entries;
    }

    [Fact]
    public void RunPipeline_ExistingPhase9aAnd9bFixtures_MatchesGoldenOutput()
    {
        var (decisions9a, jungleClear9a) = RunPipeline("9a", "match.json", "timeline.json");
        var (decisions9b, jungleClear9b) = RunPipeline("9b", "match-9b.json", "timeline-9b.json");

        var report = new
        {
            Decisions = decisions9a.Concat(decisions9b).ToList(),
            JungleClear = jungleClear9a.Concat(jungleClear9b).ToList(),
        };

        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var actualJson = JsonSerializer.Serialize(report, options);
        var goldenJson = LoadGoldenFile("error-strength-report.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            "Error/Strength Engine output no longer matches the golden fixture. If this is an " +
            "intentional classification rule change, regenerate the golden file per the Phase 10 " +
            $"completion notes — do not edit it by hand.\n\nActual:\n{actualJson}");
    }

    [Fact]
    public void RunPipeline_QuestionableCounterjungleAndChase_ProduceCompoundErrors()
    {
        var (decisions9b, _) = RunPipeline("9b", "match-9b.json", "timeline-9b.json");

        var counterjungle = decisions9b.Single(d => d.DecisionType == "Counterjungle");
        var chase = decisions9b.Single(d => d.DecisionType == "Chase");

        Assert.True(counterjungle.ErrorCodes.Count >= 2, "expected the Questionable Counterjungle to produce compound errors");
        Assert.True(chase.ErrorCodes.Count >= 2, "expected the Questionable Chase to produce compound errors");
    }
}
