using System.Text.Json;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Ingestion.Observability;
using Clarity.Ingestion.RateLimiting;
using Clarity.Ingestion.RiotApi;
using Clarity.Ingestion.RiotApi.Json;
using Clarity.Ingestion.RiotApi.Models;
using Clarity.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace Clarity.Ingestion.MatchIngestion;

public sealed class MatchIngestionJob(
    IRiotApiClient riotApiClient,
    IAccountRepository accountRepository,
    IMatchRepository matchRepository,
    IParticipantRepository participantRepository,
    ITokenBucketLimiter rateLimiter,
    MatchIngestionOptions options,
    ILogger<MatchIngestionJob> logger) : IMatchIngestionJob
{
    public async Task<MatchIngestionResult> IngestRecentMatchesAsync(
        Guid accountId, int count = 20, CancellationToken cancellationToken = default, IMatchIngestionProgress? progress = null)
    {
        try
        {
            var result = await IngestRecentMatchesCoreAsync(accountId, count, progress, cancellationToken);
            IngestionMetrics.JobsCompleted.Add(1, new KeyValuePair<string, object?>("outcome", "success"));
            return result;
        }
        catch (Exception) when (LogFailureMetric())
        {
            // Unreachable — LogFailureMetric() always returns false, this filter exists only for
            // its side effect (recording the metric) before the exception continues to propagate.
            throw;
        }
    }

    private static bool LogFailureMetric()
    {
        IngestionMetrics.JobsCompleted.Add(1, new KeyValuePair<string, object?>("outcome", "failure"));
        return false;
    }

    private async Task<MatchIngestionResult> IngestRecentMatchesCoreAsync(
        Guid accountId, int count, IMatchIngestionProgress? progress, CancellationToken cancellationToken)
    {
        var account = await accountRepository.GetByIdAsync(accountId, cancellationToken)
            ?? throw new MatchIngestionException($"No account found with id '{accountId}'.");

        var matchIdsResult = await CallWithRateLimitRetryAsync(
            ct => riotApiClient.GetMatchIdsByPuuidAsync(account.Puuid, count, 0, ct), cancellationToken);
        var candidateMatchIds = matchIdsResult switch
        {
            RiotApiResult<IReadOnlyList<string>>.Success success => success.Value,
            RiotApiResult<IReadOnlyList<string>>.NotFound => [],
            RiotApiResult<IReadOnlyList<string>>.ParseError parseError =>
                throw new MatchIngestionException(parseError.Message),
            _ => throw new MatchIngestionException("Unhandled match-ID-list result."),
        };

        var existingIds = await matchRepository.GetExistingRiotMatchIdsAsync(candidateMatchIds, cancellationToken);
        var newMatchIds = candidateMatchIds.Where(id => !existingIds.Contains(id)).ToList();

        if (progress is not null)
        {
            await progress.MatchListFetchedAsync(candidateMatchIds.Count, existingIds.Count, cancellationToken);
        }

        var ingested = 0;
        var skippedNonRanked = 0;
        var skippedNotFound = 0;
        var newlyIngestedMatchIds = new List<Guid>();
        var failedRiotMatchIds = new List<string>();

        foreach (var matchId in newMatchIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (outcome, matchDto, timelineDto) = await FetchMatchAsync(matchId, cancellationToken);
            switch (outcome)
            {
                case MatchFetchOutcome.SkippedNotRanked:
                    skippedNonRanked++;
                    break;
                case MatchFetchOutcome.SkippedNotFound:
                    skippedNotFound++;
                    break;
                case MatchFetchOutcome.Failed:
                    failedRiotMatchIds.Add(matchId);
                    break;
                case MatchFetchOutcome.Stored:
                    newlyIngestedMatchIds.Add(await StoreMatchAsync(account, matchId, matchDto!, timelineDto!, cancellationToken));
                    ingested++;
                    break;
            }

            if (progress is not null)
            {
                await progress.MatchProcessedAsync(matchId, outcome, cancellationToken);
            }
        }

        var linkedExistingMatchIds = await LinkExistingMatchesAsync(account, existingIds, cancellationToken);

        return new MatchIngestionResult(
            candidateMatchIds.Count, ingested, existingIds.Count, skippedNonRanked, skippedNotFound,
            newlyIngestedMatchIds, linkedExistingMatchIds, failedRiotMatchIds);
    }

    /// <summary>
    /// Fetches one match and, if it is ranked, its timeline. Riot-side failures for this one match are
    /// returned as <see cref="MatchFetchOutcome.Failed"/> so the batch continues; cancellation of the
    /// batch itself still propagates.
    /// </summary>
    private async Task<(MatchFetchOutcome Outcome, MatchDto? Match, MatchTimelineDto? Timeline)> FetchMatchAsync(
        string matchId, CancellationToken cancellationToken)
    {
        try
        {
            var matchResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchByIdAsync(matchId, ct), cancellationToken);
            if (matchResult is RiotApiResult<MatchDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} 404'd on fetch (likely a remade/cancelled game) — skipping.", matchId);
                return (MatchFetchOutcome.SkippedNotFound, null, null);
            }

            if (matchResult is RiotApiResult<MatchDto>.ParseError matchParseError)
            {
                logger.LogWarning("Match {MatchId} failed to parse: {Message} — marking it failed.", matchId, matchParseError.Message);
                return (MatchFetchOutcome.Failed, null, null);
            }

            var matchDto = ((RiotApiResult<MatchDto>.Success)matchResult).Value;

            if (!options.RankedQueueIds.Contains(matchDto.Info.QueueId))
            {
                return (MatchFetchOutcome.SkippedNotRanked, null, null);
            }

            var timelineResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchTimelineByIdAsync(matchId, ct), cancellationToken);
            if (timelineResult is RiotApiResult<MatchTimelineDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} has no timeline available — skipping.", matchId);
                return (MatchFetchOutcome.SkippedNotFound, null, null);
            }

            if (timelineResult is RiotApiResult<MatchTimelineDto>.ParseError timelineParseError)
            {
                logger.LogWarning("Timeline for {MatchId} failed to parse: {Message} — marking it failed.", matchId, timelineParseError.Message);
                return (MatchFetchOutcome.Failed, null, null);
            }

            return (MatchFetchOutcome.Stored, matchDto, ((RiotApiResult<MatchTimelineDto>.Success)timelineResult).Value);
        }
        catch (Exception ex) when (IsSingleMatchRiotFailure(ex, cancellationToken))
        {
            logger.LogWarning(ex, "Fetching match {MatchId} failed — marking it failed and continuing the batch.", matchId);
            return (MatchFetchOutcome.Failed, null, null);
        }
    }

    /// <summary>
    /// An HttpClient timeout surfaces as a TaskCanceledException without the caller's token being cancelled.
    /// A rejected API key is not a single-match failure: every later call would fail the same way.
    /// </summary>
    private static bool IsSingleMatchRiotFailure(Exception ex, CancellationToken cancellationToken) =>
        ex is RiotApiUnexpectedStatusException { IsApiKeyRejected: false } or HttpRequestException ||
        (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    private async Task<Guid> StoreMatchAsync(
        Account account, string matchId, MatchDto matchDto, MatchTimelineDto timelineDto, CancellationToken cancellationToken)
    {
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = matchId,
            GameVersion = matchDto.Info.GameVersion,
            QueueId = matchDto.Info.QueueId,
            GameStartUtc = DateTimeOffset.FromUnixTimeMilliseconds(matchDto.Info.GameStartTimestamp),
            DurationSeconds = ResolveDurationSeconds(matchDto.Info),
        };

        var rawMatchJson = JsonSerializer.Serialize(matchDto, RiotApiJsonOptions.Default);
        var rawTimelineJson = JsonSerializer.Serialize(timelineDto, RiotApiJsonOptions.Default);

        await matchRepository.AddAsync(match, rawMatchJson, rawTimelineJson, cancellationToken);

        var ownParticipant = matchDto.Info.Participants.SingleOrDefault(p => p.Puuid == account.Puuid);
        if (ownParticipant is null)
        {
            logger.LogWarning(
                "Match {MatchId} has no participant matching account {AccountId}'s PUUID — skipping participant linkage.",
                matchId, account.Id);
        }
        else
        {
            await participantRepository.AddAsync(BuildParticipant(match.Id, account.Id, ownParticipant), cancellationToken);
        }

        return match.Id;
    }

    /// <summary>
    /// A match is stored once, by whichever linked account ingested it first, with only that account's
    /// participant row. When another linked account played in it too, this adds that account's row
    /// from the stored raw JSON (no Riot API call), so the match also belongs to, and can be analyzed
    /// for, that player.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> LinkExistingMatchesAsync(
        Account account, IEnumerable<string> existingRiotMatchIds, CancellationToken cancellationToken)
    {
        var linked = new List<Guid>();

        foreach (var riotMatchId in existingRiotMatchIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var match = await matchRepository.GetByRiotMatchIdAsync(riotMatchId, cancellationToken);
            if (match is null)
            {
                continue;
            }

            var participants = await participantRepository.GetByMatchIdAsync(match.Id, cancellationToken);
            if (participants.Any(p => p.Puuid == account.Puuid))
            {
                continue;
            }

            var rawMatchJson = await matchRepository.GetRawMatchJsonAsync(match.Id, cancellationToken);
            MatchDto? matchDto = null;
            try
            {
                matchDto = rawMatchJson is null ? null : JsonSerializer.Deserialize<MatchDto>(rawMatchJson, RiotApiJsonOptions.Default);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Stored raw JSON for match {MatchId} failed to parse — not linking account {AccountId}.", riotMatchId, account.Id);
            }

            var ownParticipant = matchDto?.Info.Participants.SingleOrDefault(p => p.Puuid == account.Puuid);
            if (ownParticipant is null)
            {
                logger.LogWarning(
                    "Stored match {MatchId} has no usable participant data for account {AccountId} — not linking it.",
                    riotMatchId, account.Id);
                continue;
            }

            await participantRepository.AddAsync(BuildParticipant(match.Id, account.Id, ownParticipant), cancellationToken);
            linked.Add(match.Id);
        }

        return linked;
    }

    private static Participant BuildParticipant(Guid matchId, Guid accountId, ParticipantDto ownParticipant) => new()
    {
        Id = Guid.CreateVersion7(),
        MatchId = matchId,
        AccountId = accountId,
        Puuid = ownParticipant.Puuid,
        ChampionId = ownParticipant.ChampionId,
        ChampionName = ownParticipant.ChampionName,
        TeamId = ownParticipant.TeamId,
        Role = ParseRole(ownParticipant.TeamPosition),
        Win = ownParticipant.Win,
    };

    /// <summary>Maps Riot's <c>teamPosition</c> string (TOP/JUNGLE/MIDDLE/BOTTOM/UTILITY) to the domain <see cref="Role"/> enum.</summary>
    private static Role ParseRole(string teamPosition) => teamPosition.ToUpperInvariant() switch
    {
        "TOP" => Role.Top,
        "JUNGLE" => Role.Jungle,
        "MIDDLE" => Role.Middle,
        "BOTTOM" => Role.Bottom,
        "UTILITY" => Role.Support,
        _ => Role.Jungle,
    };

    /// <summary>Post-11.20 patches report GameDuration in seconds when GameEndTimestamp is present; earlier patches report milliseconds (Phase 4's MatchInfoDto doc comment).</summary>
    private static int ResolveDurationSeconds(MatchInfoDto info) =>
        info.GameEndTimestamp.HasValue ? (int)info.GameDuration : (int)(info.GameDuration / 1000);

    private async Task<RiotApiResult<T>> CallWithRateLimitRetryAsync<T>(
        Func<CancellationToken, Task<RiotApiResult<T>>> call, CancellationToken cancellationToken)
    {
        while (true)
        {
            await rateLimiter.WaitForSlotAsync(cancellationToken);
            var result = await call(cancellationToken);
            if (result is RiotApiResult<T>.RateLimited rateLimited)
            {
                logger.LogInformation("Rate limited by Riot; backing off {RetryAfter} before retrying.", rateLimited.RetryAfter);
                rateLimiter.ReportRateLimited(rateLimited.RetryAfter);
                continue;
            }

            return result;
        }
    }
}
