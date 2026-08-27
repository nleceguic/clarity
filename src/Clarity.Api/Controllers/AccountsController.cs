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
    IMatchIngestionJob matchIngestionJob) : ClarityControllerBase
{
    /// <summary>Default match count for on-demand ingestion when the caller doesn't specify one — mirrors <see cref="IMatchIngestionJob.IngestRecentMatchesAsync"/>'s own default.</summary>
    private const int DefaultIngestCount = 20;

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
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Account not found", detail: $"No account found with id '{id}'.");
        }

        if (account.PlayerId != callerPlayerId)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your account", detail: "This account is linked to a different player.");
        }

        var effectiveCount = count is > 0 ? count.Value : DefaultIngestCount;
        var result = await matchIngestionJob.IngestRecentMatchesAsync(id, effectiveCount, cancellationToken);

        return Ok(new IngestMatchesResponse(
            result.CandidateMatchIds, result.NewMatchesIngested, result.AlreadyIngested, result.SkippedNonRanked, result.SkippedNotFound));
    }

    [HttpPost("link")]
    public async Task<IActionResult> Link([FromBody] LinkAccountRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        if (string.IsNullOrWhiteSpace(request.GameName) ||
            string.IsNullOrWhiteSpace(request.TagLine) ||
            string.IsNullOrWhiteSpace(request.Region))
        {
            return BadRequest(new { message = "gameName, tagLine, and region are all required." });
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
            return BadRequest(new { message = ex.Message });
        }
        catch (AccountNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (AccountAlreadyLinkedException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (RiotApiRateLimitedException ex)
        {
            if (ex.RetryAfter is { } retryAfter)
            {
                Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message });
        }
        catch (RiotApiUnexpectedResponseException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = ex.Message });
        }
    }
}
