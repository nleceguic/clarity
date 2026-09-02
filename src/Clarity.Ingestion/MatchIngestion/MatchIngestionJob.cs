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
        Guid accountId, int count = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await IngestRecentMatchesCoreAsync(accountId, count, cancellationToken);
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
        Guid accountId, int count, CancellationToken cancellationToken)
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

        var ingested = 0;
        var skippedNonRanked = 0;
        var skippedNotFound = 0;
        var newlyIngestedMatchIds = new List<Guid>();

        foreach (var matchId in newMatchIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var matchResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchByIdAsync(matchId, ct), cancellationToken);
            if (matchResult is RiotApiResult<MatchDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} 404'd on fetch (likely a remade/cancelled game) — skipping.", matchId);
                skippedNotFound++;
                continue;
            }

            if (matchResult is RiotApiResult<MatchDto>.ParseError matchParseError)
            {
                logger.LogWarning("Match {MatchId} failed to parse: {Message} — skipping.", matchId, matchParseError.Message);
                continue;
            }

            var matchDto = ((RiotApiResult<MatchDto>.Success)matchResult).Value;

            if (!options.RankedQueueIds.Contains(matchDto.Info.QueueId))
            {
                skippedNonRanked++;
                continue;
            }

            var timelineResult = await CallWithRateLimitRetryAsync(
                ct => riotApiClient.GetMatchTimelineByIdAsync(matchId, ct), cancellationToken);
            if (timelineResult is RiotApiResult<MatchTimelineDto>.NotFound)
            {
                logger.LogWarning("Match {MatchId} has no timeline available — skipping.", matchId);
                skippedNotFound++;
                continue;
            }

            if (timelineResult is RiotApiResult<MatchTimelineDto>.ParseError timelineParseError)
            {
                logger.LogWarning("Timeline for {MatchId} failed to parse: {Message} — skipping.", matchId, timelineParseError.Message);
                continue;
            }

            var timelineDto = ((RiotApiResult<MatchTimelineDto>.Success)timelineResult).Value;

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
                    matchId, accountId);
            }
            else
            {
                await participantRepository.AddAsync(new Participant
                {
                    Id = Guid.CreateVersion7(),
                    MatchId = match.Id,
                    AccountId = accountId,
                    Puuid = ownParticipant.Puuid,
                    ChampionId = ownParticipant.ChampionId,
                    ChampionName = ownParticipant.ChampionName,
                    TeamId = ownParticipant.TeamId,
                    Role = ParseRole(ownParticipant.TeamPosition),
                    Win = ownParticipant.Win,
                }, cancellationToken);
            }

            newlyIngestedMatchIds.Add(match.Id);
            ingested++;
        }

        return new MatchIngestionResult(
            candidateMatchIds.Count, ingested, existingIds.Count, skippedNonRanked, skippedNotFound, newlyIngestedMatchIds);
    }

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
