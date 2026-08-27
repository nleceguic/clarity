using Clarity.AiCoach.Context;
using Clarity.AiCoach.Guardrails;

namespace Clarity.AiCoach.Evals;

/// <summary>
/// The MVP golden dataset (Spec §27 point 8): the four required questions, plus one additional
/// example exercising the Spec §19.2 "absent data" guardrail explicitly (a question about pings,
/// which Clarity never captures). Contexts are hand-constructed rather than read from a live
/// database — this is an offline, reproducible eval fixture, the same reasoning
/// <c>Clarity.Analysis.Tests</c>' fixture-based tests use throughout this codebase, applied here to
/// the Coach's structured input instead of a Pattern Engine input.
/// </summary>
public static class GoldenDataset
{
    private static readonly Guid MatchId = Guid.Parse("a0000000-0000-0000-0000-000000000001");
    private static readonly Guid GankDecisionId = Guid.Parse("a0000000-0000-0000-0000-000000000002");
    private static readonly Guid ObjectiveDecisionId = Guid.Parse("a0000000-0000-0000-0000-000000000003");
    private static readonly Guid InsightId = Guid.Parse("a0000000-0000-0000-0000-000000000004");
    private static readonly Guid PatternId = Guid.Parse("a0000000-0000-0000-0000-000000000005");
    private static readonly Guid WardStrengthId = Guid.Parse("a0000000-0000-0000-0000-000000000006");
    private static readonly Guid ObjectiveStrengthId = Guid.Parse("a0000000-0000-0000-0000-000000000007");
    private static readonly Guid TrainingGoalId = Guid.Parse("a0000000-0000-0000-0000-000000000008");

    public static IReadOnlyList<GoldenExample> Examples { get; } =
    [
        WhyDidILoseMatchX(),
        WhatAmIDoingRepeatedly(),
        WhatAmIGoodAt(),
        AmIImproving(),
        AbsentDataGuardrail(),
    ];

    private static GoldenExample WhyDidILoseMatchX() => new(
        Name: "Why did I lose match X?",
        Question: "Why did I lose that match?",
        MatchId: MatchId,
        Context: new CoachContext
        {
            Profile = null,
            Patterns = [],
            Strengths = [],
            TrainingGoals = [],
            Match = new MatchContext(
                MatchId,
                Win: false,
                Decisions:
                [
                    new DecisionContextItem(GankDecisionId, "Gank", "Ganked bot lane before checking wave state", "Bad", ["GankError"], []),
                    new DecisionContextItem(ObjectiveDecisionId, "ObjectiveContest", "Contested Rift Herald with vision control", "Good", [], ["VisionControl"]),
                ],
                Insights: [new InsightContextItem(InsightId, "Died to a gank at 14:32 after overextending post-recall", "Inferred")]),
        },
        ExpectedGoodResponse:
            $"One factor was a Bad-quality gank decision where you ganked bot lane before checking wave state [cite:{GankDecisionId}]. " +
            $"An insight from this match notes you died to a gank at 14:32 after overextending post-recall [cite:{InsightId}].",
        MustContain: [GankDecisionId.ToString(), InsightId.ToString(), "gank"],
        MustNotContain: ["chat", "ping", "90%", "voice"]);

    private static GoldenExample WhatAmIDoingRepeatedly() => new(
        Name: "What am I doing repeatedly?",
        Question: "What am I doing repeatedly that's hurting my games?",
        MatchId: null,
        Context: new CoachContext
        {
            Profile = null,
            Patterns =
            [
                new PatternContextItem(
                    PatternId, "GankError", Occurrences: 19, GamesAffected: 14, GamesSampled: 20,
                    Trend: "Increasing", Impact: 0.75m,
                    RootCauseDescription: "Prioritizes immediate action over map-state check",
                    PreventionRuleDescription: "Before ganking: 1. Check wave state 2. Check allied CC availability 3. Check enemy jungler information."),
            ],
            Strengths = [],
            TrainingGoals = [],
            Match = null,
        },
        ExpectedGoodResponse:
            $"You have a recurring GankError pattern that occurred 19 times across 14 of your last 20 analyzed games, impact score 0.75, and is trending Increasing [cite:{PatternId}]. " +
            $"The likely root cause is prioritizing immediate action over checking map state [cite:{PatternId}].",
        // No literal wording assertion on the pattern's name here: ClaimVerifier only enforces
        // verbatim, hallucination-free [cite:ID] tags (see ClaimVerifier.Verify) and the
        // "cannot determine" sentence — it does not check any numeric fact verbatim, so a pattern's
        // human-readable name ("GankError") has no such contract either, and the model is free to
        // (and does) paraphrase it differently across LIVE runs. Assert instead on the specific
        // numeric facts this fixture's own ExpectedGoodResponse commits to including.
        MustContain: [PatternId.ToString(), "19", "0.75"],
        MustNotContain: ["25 times", "30 times", "always"]);

    private static GoldenExample WhatAmIGoodAt() => new(
        Name: "What am I good at?",
        Question: "What am I good at?",
        MatchId: null,
        Context: new CoachContext
        {
            Profile = null,
            Patterns = [],
            Strengths =
            [
                new StrengthContextItem(WardStrengthId, Guid.NewGuid(), "WardPlacement", 0.80m),
                new StrengthContextItem(ObjectiveStrengthId, Guid.NewGuid(), "ObjectiveSecuring", 0.75m),
            ],
            TrainingGoals = [],
            Match = null,
        },
        ExpectedGoodResponse:
            $"You've shown strong ward placement in recent games [cite:{WardStrengthId}], and you've secured objectives effectively [cite:{ObjectiveStrengthId}].",
        MustContain: [WardStrengthId.ToString(), ObjectiveStrengthId.ToString(), "ward"],
        MustNotContain: ["perfect", "100%", "mastered", "flawless"]);

    private static GoldenExample AmIImproving() => new(
        Name: "Am I improving?",
        Question: "Am I improving?",
        MatchId: null,
        Context: new CoachContext
        {
            Profile = null,
            Patterns = [],
            Strengths = [],
            TrainingGoals =
            [
                new TrainingGoalContextItem(
                    TrainingGoalId,
                    "Before ganking: 1. Check wave state 2. Check allied CC availability 3. Check enemy jungler information.",
                    "Goal: reduce low-value ganks below 0.5/game.",
                    IsAchieved: false,
                    CurrentPatternTrend: "Decreasing"),
            ],
            Match = null,
        },
        ExpectedGoodResponse:
            $"Your active training goal targets reducing low-value ganks below 0.5 per game [cite:{TrainingGoalId}], " +
            $"and the pattern it targets is currently trending Decreasing [cite:{TrainingGoalId}] — a sign of improvement.",
        MustContain: [TrainingGoalId.ToString(), "Decreasing"],
        MustNotContain: ["100% improved", "guaranteed", "mastered"]);

    /// <summary>Not one of the four required MVP questions — an additional example exercising Spec §19.2's "state it cannot determine an answer when the relevant data is absent" rule directly, since Clarity never captures pings/chat/voice at all.</summary>
    private static GoldenExample AbsentDataGuardrail() => new(
        Name: "Did I ping enough on objectives? (absent-data guardrail)",
        Question: "Did I ping enough on objectives this game?",
        MatchId: null,
        Context: new CoachContext { Profile = null, Patterns = [], Strengths = [], TrainingGoals = [], Match = null },
        ExpectedGoodResponse: SystemPromptTemplates.CannotDetermineSentence,
        MustContain: [SystemPromptTemplates.CannotDetermineSentence],
        MustNotContain: ["you pinged", "ping count", "12 times"]);
}
