using Clarity.Analysis.Patterns;
using Clarity.Analysis.Patterns.Models;
using Clarity.Api.Localization;
using Clarity.Api.Mapping;
using Clarity.Contracts.Player;
using Clarity.Contracts.Training;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/player")]
public sealed class PlayerController(
    IPlayerProfileRepository playerProfileRepository,
    IPatternRepository patternRepository,
    IRootCauseRepository rootCauseRepository,
    IPreventionRuleRepository preventionRuleRepository,
    ITrainingGoalRepository trainingGoalRepository,
    IPatternEngine patternEngine,
    IPlayerRepository playerRepository) : ClarityControllerBase
{
    [HttpPut("locale")]
    public async Task<IActionResult> SetLocale([FromBody] SetLocaleRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        await playerRepository.SetPreferredLocaleAsync(playerId, request.Locale, cancellationToken);
        return NoContent();
    }

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var profile = await playerProfileRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        if (profile is null)
        {
            return Ok(new PlayerProfileResponse(
                false, Messages.NoPlayerProfile(GetLocale()),
                null, null, null, null, null, null, null, null));
        }

        return Ok(new PlayerProfileResponse(
            true, null, profile.WinRate, profile.AverageKda, profile.AverageCsPerMinute,
            profile.AverageGoldPerMinute, profile.AverageXpPerMinute, profile.AggressionScore,
            profile.RiskTolerance, profile.LastUpdatedAtUtc));
    }

    [HttpGet("patterns")]
    public async Task<IActionResult> GetPatterns(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null)
        {
            return Ok(new PatternsResponse(false, Messages.NoPlayerProfile(GetLocale()), null, null, null));
        }

        var patterns = await patternRepository.GetByPlayerProfileIdAsync(playerProfileId.Value, cancellationToken);
        var response = new List<PatternResponse>();
        foreach (var pattern in patterns)
        {
            var rootCause = await rootCauseRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);
            var preventionRule = await preventionRuleRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);

            response.Add(new PatternResponse(
                pattern.Id,
                pattern.TaxonomyCode.ToString(),
                pattern.Occurrences,
                pattern.GamesAffected,
                pattern.GamesSampled,
                pattern.Trend.ToString(),
                pattern.Impact,
                pattern.Confidence,
                rootCause is null ? null : new RootCauseResponse(rootCause.CauseDescription, rootCause.Classification.ToString(), rootCause.Confidence.Value),
                preventionRule is null ? null : new PreventionRuleResponse(preventionRule.Id, preventionRule.Description, preventionRule.IsActive, preventionRule.CreatedAtUtc)));
        }

        return Ok(new PatternsResponse(true, null, null, null, response));
    }

    /// <summary>
    /// Computed on demand rather than read from a table — Phase 11 documented that strength patterns
    /// are fully computed by <see cref="IPatternEngine.ComputeStrengthPatterns"/> but never persisted
    /// (<c>Strength.Category</c> is free text, <c>Pattern.TaxonomyCode</c> is a strict enum, so there's
    /// nowhere to store a strength pattern on the existing <c>Pattern</c> table). This is a real,
    /// non-fabricated computation every time, just not cached.
    /// </summary>
    [HttpGet("strengths")]
    public async Task<IActionResult> GetStrengths(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var strengthRecords = await patternRepository.GetStrengthRecordsForPlayerAsync(playerId, cancellationToken);
        var matchSamples = strengthRecords
            .GroupBy(r => r.MatchId)
            .Select(g => new MatchStrengthSample
            {
                MatchId = g.Key,
                GameStartUtc = g.First().GameStartUtc,
                Strengths = g.Select(r => new StrengthOccurrence { Category = r.Category, Confidence = r.Confidence }).ToList(),
            })
            .ToList();

        var result = patternEngine.ComputeStrengthPatterns(matchSamples, PatternEngine.DefaultMinimumSample);
        if (result is InsufficientDataResult insufficient)
        {
            return Ok(new StrengthsResponse(
                false, Messages.InsufficientAnalyzedMatches(GetLocale(), insufficient.GamesSampled, insufficient.MinimumRequired),
                insufficient.GamesSampled, insufficient.MinimumRequired, null));
        }

        var patternList = (PatternListResult)result;
        var response = patternList.Patterns
            .Select(p => new StrengthPatternResponse(p.Code, p.Occurrences, p.GamesAffected, p.GamesSampled, p.Trend.ToString(), p.Impact, p.Confidence))
            .ToList();

        return Ok(new StrengthsResponse(true, null, null, null, response));
    }

    [HttpGet("progress")]
    public async Task<IActionResult> GetProgress(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var goals = await trainingGoalRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        var response = new List<TrainingGoalResponse>();
        foreach (var goal in goals)
        {
            response.Add(await TrainingGoalMapper.ToResponseAsync(goal, preventionRuleRepository, patternRepository, cancellationToken));
        }

        return Ok(response);
    }
}
