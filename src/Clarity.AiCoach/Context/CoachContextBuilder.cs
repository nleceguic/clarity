using Clarity.Domain.Entities;
using Clarity.Domain.Knowledge;
using Clarity.Persistence.Repositories;

namespace Clarity.AiCoach.Context;

public interface ICoachContextBuilder
{
    /// <summary><paramref name="matchId"/> is optional — supplied when the question is about one specific match (Spec §27's "Why did I lose match X?"). Ownership is checked here: a match id that isn't the player's own resolves to no match context, not an error, so the model naturally answers "I don't have data for that" rather than leaking another player's data.</summary>
    Task<CoachContext> BuildAsync(Guid playerId, Guid? matchId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Assembles the AI Coach's entire view of a player, reading only already-persisted rows through
/// existing Clarity.Persistence repositories — never raw Timeline JSON, and never by invoking
/// Clarity.Analysis engines (Spec §19.1). This is a deliberately narrower rule than the general API
/// layer's: <c>PlayerController.GetStrengths</c> (Phase 14) computes strength patterns on demand via
/// <c>IPatternEngine</c>, which is fine for a human-facing read endpoint but wrong for the Coach — an
/// AI-facing context bundle should be fully reproducible/auditable from persisted facts alone. Since
/// Phase 11 never persists aggregated "strength patterns", this builder instead surfaces individual,
/// real, already-persisted <see cref="Strength"/> rows from the player's most recent matches.
/// </summary>
public sealed class CoachContextBuilder(
    IPlayerProfileRepository playerProfileRepository,
    IPatternRepository patternRepository,
    IRootCauseRepository rootCauseRepository,
    IPreventionRuleRepository preventionRuleRepository,
    ITrainingGoalRepository trainingGoalRepository,
    IMatchRepository matchRepository,
    IAccountRepository accountRepository,
    IParticipantRepository participantRepository,
    IDecisionPointRepository decisionPointRepository,
    IInsightRepository insightRepository,
    IPlayerKnowledgeStateRepository knowledgeStateRepository) : ICoachContextBuilder
{
    /// <summary>How many of the player's most recent matches to pull real <see cref="Strength"/> rows from — an MVP prompt-size/cost control, not a correctness compromise (every item included is real).</summary>
    public const int MaxRecentMatchesForStrengthContext = 5;

    public async Task<CoachContext> BuildAsync(Guid playerId, Guid? matchId, CancellationToken cancellationToken = default)
    {
        var profile = await BuildProfileSummaryAsync(playerId, cancellationToken);
        var patterns = await BuildPatternsAsync(playerId, cancellationToken);
        var trainingGoals = await BuildTrainingGoalsAsync(playerId, cancellationToken);
        var recentMatches = await matchRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        var strengths = await BuildStrengthsAsync(recentMatches.Take(MaxRecentMatchesForStrengthContext), cancellationToken);
        var matchContext = matchId is { } id ? await BuildMatchContextAsync(playerId, id, cancellationToken) : null;

        return new CoachContext
        {
            Profile = profile,
            Patterns = patterns,
            Strengths = strengths,
            TrainingGoals = trainingGoals,
            Match = matchContext,
        };
    }

    private async Task<PlayerProfileSummary?> BuildProfileSummaryAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var profile = await playerProfileRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        return profile is null
            ? null
            : new PlayerProfileSummary(
                profile.WinRate, profile.AverageKda, profile.AverageCsPerMinute, profile.AverageGoldPerMinute,
                profile.AverageXpPerMinute, profile.AggressionScore, profile.RiskTolerance);
    }

    private async Task<IReadOnlyList<PatternContextItem>> BuildPatternsAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null)
        {
            return [];
        }

        var patterns = await patternRepository.GetByPlayerProfileIdAsync(playerProfileId.Value, cancellationToken);
        var items = new List<PatternContextItem>();
        foreach (var pattern in patterns)
        {
            var rootCause = await rootCauseRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);
            var preventionRule = await preventionRuleRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);

            items.Add(new PatternContextItem(
                pattern.Id, pattern.TaxonomyCode.ToString(), pattern.Occurrences, pattern.GamesAffected,
                pattern.GamesSampled, pattern.Trend.ToString(), pattern.Impact,
                rootCause?.CauseDescription, preventionRule?.Description, pattern.Confidence));
        }

        return items;
    }

    private async Task<IReadOnlyList<TrainingGoalContextItem>> BuildTrainingGoalsAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var goals = await trainingGoalRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        var items = new List<TrainingGoalContextItem>();
        foreach (var goal in goals)
        {
            string? currentTrend = null;
            if (goal.PreventionRuleId is { } ruleId)
            {
                var rule = await preventionRuleRepository.GetByIdAsync(ruleId, cancellationToken);
                if (rule is not null)
                {
                    var pattern = await patternRepository.GetByIdAsync(rule.PatternId, cancellationToken);
                    currentTrend = pattern?.Trend.ToString();
                }
            }

            items.Add(new TrainingGoalContextItem(goal.Id, goal.Description, goal.TargetMetricDescription, goal.IsAchieved, currentTrend));
        }

        return items;
    }

    private async Task<IReadOnlyList<StrengthContextItem>> BuildStrengthsAsync(
        IEnumerable<PlayerMatchRecord> recentMatches, CancellationToken cancellationToken)
    {
        var items = new List<StrengthContextItem>();
        foreach (var record in recentMatches)
        {
            var aggregates = await decisionPointRepository.GetAggregatesByParticipantIdAsync(record.ParticipantId, cancellationToken);
            foreach (var aggregate in aggregates)
            {
                items.AddRange(aggregate.Strengths.Select(s => new StrengthContextItem(s.Id, record.Match.Id, s.Category, s.Confidence.Value)));
            }
        }

        return items;
    }

    private async Task<MatchContext?> BuildMatchContextAsync(Guid playerId, Guid matchId, CancellationToken cancellationToken)
    {
        var match = await matchRepository.GetByIdAsync(matchId, cancellationToken);
        if (match is null)
        {
            return null;
        }

        var accountIds = (await accountRepository.GetAllByPlayerIdAsync(playerId, cancellationToken))
            .Select(a => a.Id)
            .ToHashSet();
        var participants = await participantRepository.GetByMatchIdAsync(matchId, cancellationToken);
        var mine = participants.SingleOrDefault(p => accountIds.Contains(p.AccountId));
        if (mine is null)
        {
            // Not the caller's match — treated as absent data, not an ownership error, so the
            // model's own "I don't have data for that" behavior handles it (Spec §19.2).
            return null;
        }

        var aggregates = await decisionPointRepository.GetAggregatesByParticipantIdAsync(mine.Id, cancellationToken);
        var knowledgeRows = (await knowledgeStateRepository.GetByParticipantAtTimestampsAsync(
            mine.Id, aggregates.Select(a => a.DecisionPoint.TimestampMs).ToList(), cancellationToken))
            .ToLookup(r => r.TimestampMs);
        var decisions = aggregates
            .Select(a => new DecisionContextItem(
                a.DecisionPoint.Id,
                a.DecisionPoint.Type.ToString(),
                a.Decision?.ActionDescription,
                a.DecisionPoint.Quality.Level.ToString(),
                a.Errors.Select(e => e.TaxonomyCode.ToString()).ToList(),
                a.Strengths.Select(s => s.Category).ToList(),
                KnowledgeSnapshotBuilder.Build(a.DecisionPoint.TimestampMs, knowledgeRows[a.DecisionPoint.TimestampMs])))
            .ToList();

        var insights = (await insightRepository.GetByParticipantIdAsync(mine.Id, cancellationToken))
            .Select(i => new InsightContextItem(i.Id, i.Summary, i.Classification.ToString()))
            .ToList();

        return new MatchContext(matchId, mine.Win, decisions, insights);
    }
}
