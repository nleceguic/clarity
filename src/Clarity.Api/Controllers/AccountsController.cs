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
    IAnalysisRunScheduler analysisRunScheduler,
    ILogger<AccountsController> logger) : ClarityControllerBase
{
    /// <summary>Default match count for a sync when the caller doesn't specify one — mirrors <see cref="IMatchIngestionJob.IngestRecentMatchesAsync"/>'s own default.</summary>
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

    /// <summary>
    /// Starts a sync for the account and returns 202 at once with the run's state and a Location to poll
    /// (GET /api/v1/analysis/{runId}). Clarity.Worker fetches and analyzes the matches. If the account
    /// already has an active run, that run is returned instead of starting a second one.
    /// </summary>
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

        var effectiveCount = count is > 0 ? count.Value : DefaultIngestCount;
        var start = await analysisRunScheduler.StartSyncAsync(callerPlayerId, id, effectiveCount, cancellationToken);
        return Accepted(AnalysisController.RunLocation(start.Run.Id), AnalysisRunResponseMapper.ToResponse(start.Run, GetLocale()));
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

            var analysisRunId = await TryStartSyncAfterLinkAsync(playerId, account.Id, cancellationToken);
            return Ok(new LinkAccountResponse(account.Id, account.Puuid, account.SummonerLevel, currentRank, analysisRunId));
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

    /// <summary>Linking triggers the same sync as POST /ingest. A failure to queue it doesn't undo the link.</summary>
    private async Task<Guid?> TryStartSyncAfterLinkAsync(Guid playerId, Guid accountId, CancellationToken cancellationToken)
    {
        try
        {
            var start = await analysisRunScheduler.StartSyncAsync(playerId, accountId, DefaultIngestCount, cancellationToken);
            return start.Run.Id;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Account {AccountId} was linked but its first sync could not be queued.", accountId);
            return null;
        }
    }
}
