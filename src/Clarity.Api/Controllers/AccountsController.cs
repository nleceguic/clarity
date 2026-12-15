using Clarity.Api.Localization;
using Clarity.Api.Services;
using Clarity.Contracts.Accounts;
using Clarity.Ingestion.AccountLinking;
using Clarity.Ingestion.MatchIngestion;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/accounts")]
public sealed class AccountsController(
    IAccountLinkingService accountLinkingService,
    IAccountRepository accountRepository,
    IMatchIngestionJob matchIngestionJob,
    IMatchAnalysisRunner matchAnalysisRunner,
    IPlayerProfileCalculator playerProfileCalculator,
    IPlayerAnalysisRunner playerAnalysisRunner,
    IChampionRecommendationCalculator championRecommendationCalculator,
    ILogger<AccountsController> logger) : ClarityControllerBase
{
    /// <summary>Default match count for on-demand ingestion when the caller doesn't specify one — mirrors <see cref="IMatchIngestionJob.IngestRecentMatchesAsync"/>'s own default.</summary>
    private const int DefaultIngestCount = 20;

    [HttpGet]
    public async Task<IActionResult> GetAccounts(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var callerPlayerId))
        {
            return Unauthenticated();
        }

        var accounts = await accountRepository.GetAllByPlayerIdAsync(callerPlayerId, cancellationToken);
        var response = accounts.Select(a => new AccountSummaryResponse(
            a.Id, a.RiotGameName, a.RiotTagLine, a.Region, a.SummonerLevel,
            a.CurrentRankTier is null ? null : new CurrentRankResponse(a.CurrentRankTier, a.CurrentRankDivision!, a.CurrentRankLeaguePoints!.Value)))
            .ToList();

        return Ok(response);
    }

    [HttpPost("{id:guid}/ingest")]
    public async Task<IActionResult> Ingest(Guid id, [FromQuery] int? count, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var callerPlayerId))
        {
            return Unauthenticated();
        }

        var account = await accountRepository.GetByIdAsync(id, cancellationToken);
        if (account is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Account not found", detail: Messages.AccountNotFound(GetLocale(), id));
        }

        if (account.PlayerId != callerPlayerId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your account", detail: Messages.NotYourAccount(GetLocale()));
        }

        var locale = GetLocale();
        var effectiveCount = count is > 0 ? count.Value : DefaultIngestCount;
        var result = await matchIngestionJob.IngestRecentMatchesAsync(id, effectiveCount, cancellationToken);

        // Reconstruction + decision detection, on demand, right after ingestion — rather than
        // waiting for Worker's hourly recurring job to get around to it. Best-effort per match: one
        // bad match's analysis failing shouldn't fail the whole ingest response. Already-stored
        // matches this account was just linked to are analyzed too; participants that already have
        // analysis rows are left untouched by the runner, so only the new one is analyzed.
        var matchesAnalyzed = 0;
        foreach (var matchId in result.NewlyIngestedMatchIds.Concat(result.LinkedExistingMatchIds))
        {
            try
            {
                if (await matchAnalysisRunner.AnalyzeAsync(matchId, cancellationToken))
                {
                    matchesAnalyzed++;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Analysis failed for match {MatchId} — leaving it un-analyzed for the next attempt.", matchId);
            }
        }

        if (matchesAnalyzed > 0)
        {
            try
            {
                // Patterns key off PlayerProfile existing (Spec §16/§18 dependency) — recompute the
                // profile first so the pattern run below isn't gated on a still-missing row.
                await playerProfileCalculator.RecomputeAsync(callerPlayerId, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "PlayerProfile recomputation failed for player {PlayerId}.", callerPlayerId);
            }

            try
            {
                await playerAnalysisRunner.RunAsync(callerPlayerId, locale, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Pattern recomputation failed for player {PlayerId} after ingesting {MatchCount} newly-analyzed matches.", callerPlayerId, matchesAnalyzed);
            }

            try
            {
                await championRecommendationCalculator.RecomputeAsync(callerPlayerId, locale, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Champion recommendation generation failed for player {PlayerId}.", callerPlayerId);
            }
        }

        return Ok(new IngestMatchesResponse(
            result.CandidateMatchIds, result.NewMatchesIngested, result.AlreadyIngested, result.SkippedNonRanked, result.SkippedNotFound, matchesAnalyzed));
    }

    [HttpPost("link")]
    public async Task<IActionResult> Link([FromBody] LinkAccountRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var locale = GetLocale();

        if (string.IsNullOrWhiteSpace(request.GameName) ||
            string.IsNullOrWhiteSpace(request.TagLine) ||
            string.IsNullOrWhiteSpace(request.Region))
        {
            return BadRequest(new { message = Messages.AccountLinkFieldsRequired(locale) });
        }

        try
        {
            var account = await accountLinkingService.LinkAccountAsync(
                playerId, request.GameName, request.TagLine, request.Region, cancellationToken);

            var currentRank = account.CurrentRankTier is null
                ? null
                : new CurrentRankResponse(account.CurrentRankTier, account.CurrentRankDivision!, account.CurrentRankLeaguePoints!.Value);

            return Ok(new LinkAccountResponse(account.Id, account.Puuid, account.SummonerLevel, currentRank));
        }
        catch (UnsupportedRegionException ex)
        {
            return BadRequest(new { message = Messages.UnsupportedRegion(locale, ex.Region) });
        }
        catch (AccountNotFoundException ex)
        {
            return NotFound(new { message = Messages.AccountNotFoundOnRiot(locale, ex.GameName, ex.TagLine) });
        }
        catch (AccountAlreadyLinkedException ex)
        {
            return Conflict(new { message = Messages.AccountAlreadyLinked(locale, ex.Puuid) });
        }
        catch (RiotApiRateLimitedException ex)
        {
            if (ex.RetryAfter is { } retryAfter)
            {
                Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = Messages.RiotApiRateLimited(locale) });
        }
        catch (RiotApiUnexpectedResponseException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = Messages.RiotApiUnexpectedResponse(locale) });
        }
    }
}
