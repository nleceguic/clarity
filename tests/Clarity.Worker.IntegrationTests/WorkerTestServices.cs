using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Prevention;
using Clarity.Persistence;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Clarity.Worker.Profile;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clarity.Worker.IntegrationTests;

/// <summary>The Worker's real analysis services over one DbContext, wired as Program.cs wires them, minus the AI fallback.</summary>
public static class WorkerTestServices
{
    public static AnalysisPipelineOrchestrator Orchestrator(ClarityDbContext dbContext) => new(
        dbContext,
        new GameStateReconstructor(),
        new ReconstructedTimelineRepository(dbContext),
        new PlayerKnowledgeEngine(),
        new ParticipantRepository(dbContext),
        new PlayerKnowledgeStateRepository(dbContext),
        new DecisionPointDetector(),
        new DecisionScorer(),
        new DecisionQualityClassifier(),
        new ErrorClassifier(),
        new StrengthClassifier(),
        new PatternEngine(),
        new RootCauseEngine(new DefaultUnavailableCausalHypothesisProvider()),
        new DecisionPointRepository(dbContext),
        new PatternRepository(dbContext),
        new RootCauseRepository(dbContext),
        new PreventionRuleRepository(dbContext),
        new PlayerRepository(dbContext),
        new PostgresAdvisoryLock(dbContext),
        NullLogger<AnalysisPipelineOrchestrator>.Instance);

    public static PlayerProfileCalculator ProfileCalculator(ClarityDbContext dbContext) => new(
        dbContext,
        new MatchRepository(dbContext),
        new ParticipantRepository(dbContext),
        new ReconstructedTimelineRepository(dbContext),
        new DecisionPointRepository(dbContext),
        new PlayerProfileRepository(dbContext),
        NullLogger<PlayerProfileCalculator>.Instance);

    public static ChampionRecommendationCalculator ChampionRecommendationCalculator(ClarityDbContext dbContext) => new(
        ProfileCalculator(dbContext),
        new PlayerProfileRepository(dbContext),
        new ChampionProfileRepository(dbContext),
        new ChampionRecommendationRepository(dbContext),
        NullLogger<ChampionRecommendationCalculator>.Instance);
}
