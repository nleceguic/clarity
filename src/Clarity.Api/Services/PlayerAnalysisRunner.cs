using Clarity.Analysis.Patterns;
using Clarity.Analysis.Patterns.Models;
using Clarity.Analysis.Prevention;
using Clarity.Analysis.Prevention.Models;
using Clarity.Api.Localization;
using Clarity.Contracts.Analysis;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence.Repositories;

namespace Clarity.Api.Services;

public interface IPlayerAnalysisRunner
{
    /// <summary>
    /// Runs the Pattern Engine (Spec §16) and, for each freshly-computed pattern, the Root Cause
    /// Engine + Prevention Rule Generator (Spec §17) for one player, synchronously, and persists the
    /// results exactly like <c>Clarity.Worker</c>'s scheduled batch orchestrator does — this is the
    /// same logic, triggered on demand for one player instead of in a nightly batch for all players.
    /// A small, deliberate duplication versus referencing Clarity.Worker directly, which this phase's
    /// constraints don't authorize touching (and which is a separate deployable in any case).
    /// </summary>
    Task<AnalysisRunResponse> RunAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default);
}

public sealed class PlayerAnalysisRunner(
    IPatternRepository patternRepository,
    IPatternEngine patternEngine,
    IRootCauseEngine rootCauseEngine,
    IRootCauseRepository rootCauseRepository,
    IPreventionRuleRepository preventionRuleRepository,
    IAnalysisRunStore analysisRunStore) : IPlayerAnalysisRunner
{
    public static readonly EngineVersion CurrentEngineVersion = new(1, 0, 0);

    public async Task<AnalysisRunResponse> RunAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default)
    {
        var computedAtUtc = DateTimeOffset.UtcNow;

        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null)
        {
            return Unavailable(Messages.NoPlayerProfile(locale), computedAtUtc);
        }

        var errorRecords = await patternRepository.GetErrorRecordsForPlayerAsync(playerId, cancellationToken);
        var matchSamples = errorRecords
            .GroupBy(r => r.MatchId)
            .Select(g => new MatchErrorSample
            {
                MatchId = g.Key,
                GameStartUtc = g.First().GameStartUtc,
                Errors = g.Select(r => new ErrorOccurrence
                {
                    TaxonomyCode = r.TaxonomyCode,
                    Severity = r.Severity,
                    Confidence = r.Confidence,
                }).ToList(),
            })
            .ToList();

        var result = patternEngine.ComputeErrorPatterns(matchSamples, PatternEngine.DefaultMinimumSample);
        if (result is InsufficientDataResult insufficient)
        {
            return Unavailable(
                Messages.InsufficientAnalyzedMatches(locale, insufficient.GamesSampled, insufficient.MinimumRequired), computedAtUtc);
        }

        var patternList = (PatternListResult)result;
        foreach (var computed in patternList.Patterns)
        {
            var pattern = new Pattern
            {
                Id = Guid.NewGuid(),
                PlayerProfileId = playerProfileId.Value,
                TaxonomyCode = Enum.Parse<ErrorTaxonomyCode>(computed.Code),
                Occurrences = computed.Occurrences,
                GamesAffected = computed.GamesAffected,
                GamesSampled = computed.GamesSampled,
                Trend = computed.Trend,
                Impact = computed.Impact,
            };

            await patternRepository.UpsertAsync(pattern, cancellationToken);
        }

        // UpsertAsync updates an existing row in place (keeping its original id), so the
        // authoritative PatternId for each taxonomy code is re-read rather than assumed — same
        // resolution AnalysisPipelineOrchestrator uses for the identical problem.
        var persistedPatterns = await patternRepository.GetByPlayerProfileIdAsync(playerProfileId.Value, cancellationToken);

        var rootCausesComputed = 0;
        var preventionRulesGenerated = 0;
        foreach (var computed in patternList.Patterns)
        {
            var persisted = persistedPatterns.SingleOrDefault(p => p.TaxonomyCode.ToString() == computed.Code);
            if (persisted is null)
            {
                continue;
            }

            var (rootCauseComputed, preventionRuleAdded) = await DetermineRootCauseAndGeneratePreventionRuleAsync(persisted, locale, cancellationToken);
            rootCausesComputed += rootCauseComputed ? 1 : 0;
            preventionRulesGenerated += preventionRuleAdded ? 1 : 0;
        }

        var runId = Guid.NewGuid();
        var response = new AnalysisRunResponse(
            runId, "Completed", true, null, patternList.Patterns.Count, rootCausesComputed, preventionRulesGenerated, computedAtUtc);
        analysisRunStore.Save(new AnalysisRunRecord(runId, playerId, response));
        return response;
    }

    /// <summary>
    /// Mirrors <c>AnalysisPipelineOrchestrator.DetermineRootCauseAndGeneratePreventionRuleAsync</c>.
    /// <see cref="RootCauseEvidence.EvidenceRatios"/> is empty here for the same documented reason: no
    /// wave-state/vision-timing/gold-at-reset aggregate is computed anywhere yet, so every real call
    /// resolves to <see cref="MetricClassification.Unavailable"/> today — not silently faked, and not
    /// persisted for that reason (an Unavailable root cause on every pattern would be noise).
    /// </summary>
    private async Task<(bool RootCauseComputed, bool PreventionRuleAdded)> DetermineRootCauseAndGeneratePreventionRuleAsync(
        Pattern pattern, string locale, CancellationToken cancellationToken)
    {
        var evidence = new RootCauseEvidence
        {
            Pattern = new PatternSummary
            {
                PatternId = pattern.Id,
                TaxonomyCode = pattern.TaxonomyCode,
                Occurrences = pattern.Occurrences,
                GamesAffected = pattern.GamesAffected,
                GamesSampled = pattern.GamesSampled,
                Trend = pattern.Trend,
                Impact = pattern.Impact,
            },
            EvidenceRatios = new Dictionary<string, decimal>(),
        };

        var rootCauseResult = await rootCauseEngine.DetermineRootCauseAsync(evidence, locale, cancellationToken);
        if (rootCauseResult.Classification == MetricClassification.Unavailable)
        {
            return (false, false);
        }

        var rootCause = new RootCause
        {
            Id = Guid.NewGuid(),
            PatternId = pattern.Id,
            CauseDescription = rootCauseResult.CauseDescription,
            Classification = rootCauseResult.Classification,
            Confidence = rootCauseResult.Confidence,
            EngineVersion = CurrentEngineVersion,
        };

        await rootCauseRepository.UpsertAsync(rootCause, cancellationToken);

        // Deterministic rule-code match gets the canned template; an AI-interpreted hypothesis (no
        // RuleCode — see RootCauseEngine's doc comment) still gets a real rule, built from the AI's
        // own already-computed cause text rather than left as a dead end (Spec §17.2's intent — every
        // computed cause should give the player something to act on).
        var ruleDescription = rootCauseResult.RuleCode is not null
            ? PreventionRuleGenerator.GenerateRuleDescription(rootCauseResult.RuleCode, locale)
            : rootCauseResult.Classification == MetricClassification.AiInterpreted
                ? PreventionRuleGenerator.GenerateFromAiHypothesis(
                    pattern.TaxonomyCode, pattern.Occurrences, pattern.GamesSampled, rootCauseResult.CauseDescription, locale)
                : null;
        if (ruleDescription is null)
        {
            return (true, false);
        }

        var existingRule = await preventionRuleRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);
        if (existingRule is not null)
        {
            return (true, false);
        }

        var preventionRule = new PreventionRule
        {
            Id = Guid.NewGuid(),
            PatternId = pattern.Id,
            Description = ruleDescription,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        await preventionRuleRepository.AddAsync(preventionRule, cancellationToken);
        return (true, true);
    }

    private static AnalysisRunResponse Unavailable(string reason, DateTimeOffset computedAtUtc) =>
        new(Guid.Empty, "Unavailable", false, reason, 0, 0, 0, computedAtUtc);
}
