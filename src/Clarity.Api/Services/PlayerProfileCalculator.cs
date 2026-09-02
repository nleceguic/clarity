using System.Text.Json;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.ChampionAdvisor;
using Clarity.ChampionAdvisor.Models;
using Clarity.Domain.Entities;
using Clarity.Ingestion.RiotApi.Json;
using Clarity.Ingestion.RiotApi.Models;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Api.Services;

public interface IPlayerProfileCalculator
{
    /// <summary>Recomputes and upserts a player's <see cref="PlayerProfile"/> (Spec §18.1a/b) from every
    /// one of their analyzed matches. Returns false (logged, not thrown) if the player has no
    /// reconstructed matches yet.</summary>
    Task<bool> RecomputeAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>The same performance/style computation <see cref="RecomputeAsync"/> persists, exposed
    /// directly for callers (e.g. <see cref="ChampionRecommendationCalculator"/>) that need the
    /// in-memory result without a second pass over every match. Null when the player has no analyzed
    /// matches yet.</summary>
    Task<(PerformanceProfileResult Performance, StyleProfileResult Style)?> ComputeProfilesAsync(
        Guid playerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// The "Phase 14+ caller" <see cref="PlayerPerformanceProfile"/> and <see cref="PlayerStyleProfile"/>'s
/// own doc comments describe as their missing wiring: maps already-persisted reconstructed timelines,
/// raw match JSON, and decision points into the shapes those two pure engines expect, then upserts the
/// result. On-demand duplicate of what a batch Worker job would do, matching this file's siblings
/// (<see cref="MatchAnalysisRunner"/>, <see cref="PlayerAnalysisRunner"/>).
/// </summary>
public sealed class PlayerProfileCalculator(
    ClarityDbContext dbContext,
    IMatchRepository matchRepository,
    IParticipantRepository participantRepository,
    IReconstructedTimelineRepository reconstructedTimelineRepository,
    IDecisionPointRepository decisionPointRepository,
    IPlayerProfileRepository playerProfileRepository,
    ILogger<PlayerProfileCalculator> logger) : IPlayerProfileCalculator
{
    public async Task<bool> RecomputeAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var computed = await ComputeProfilesAsync(playerId, cancellationToken);
        if (computed is null)
        {
            return false;
        }

        var (performance, style) = computed.Value;

        await playerProfileRepository.UpsertAsync(new PlayerProfile
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            WinRate = performance.WinRate,
            AverageKda = performance.AverageKda,
            AverageCsPerMinute = performance.AverageCsPerMinute,
            AverageGoldPerMinute = performance.AverageGoldPerMinute,
            AverageXpPerMinute = performance.AverageXpPerMinute,
            AggressionScore = style.AggressionScore,
            RiskTolerance = style.RiskTolerance,
            LastUpdatedAtUtc = DateTimeOffset.UtcNow,
        }, cancellationToken);

        logger.LogInformation(
            "Recomputed PlayerProfile for {PlayerId} from {GamesSampled} analyzed matches.", playerId, performance.GamesSampled);
        return true;
    }

    public async Task<(PerformanceProfileResult Performance, StyleProfileResult Style)?> ComputeProfilesAsync(
        Guid playerId, CancellationToken cancellationToken = default)
    {
        var matches = await matchRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        if (matches.Count == 0)
        {
            logger.LogInformation("Player {PlayerId} has no matches yet — skipping profile computation.", playerId);
            return null;
        }

        var performanceSamples = new List<PerformanceMatchSample>();
        var decisionSamples = new List<DecisionPointSample>();

        foreach (var record in matches)
        {
            var timeline = await reconstructedTimelineRepository.GetByMatchIdAsync(record.Match.Id, cancellationToken);
            if (timeline is null)
            {
                continue; // not analyzed yet — skip, don't fabricate zeros for it.
            }

            var participant = await participantRepository.GetByIdAsync(record.ParticipantId, cancellationToken);
            if (participant is null)
            {
                continue;
            }

            var series = JsonSerializer.Deserialize<IReadOnlyList<ParticipantFrameSeries>>(
                timeline.ParticipantFramesJson, GameStateJsonOptions.Default) ?? [];
            var ownSeries = series.SingleOrDefault(s => s.Puuid == participant.Puuid);
            if (ownSeries is null)
            {
                continue;
            }

            var events = JsonSerializer.Deserialize<IReadOnlyList<NormalizedGameEvent>>(
                timeline.NormalizedEventsJson, GameStateJsonOptions.Default) ?? [];

            var rawMatchJson = await dbContext.Matches
                .Where(m => m.Id == record.Match.Id)
                .Select(m => EF.Property<string?>(m, "RawMatchJson"))
                .SingleOrDefaultAsync(cancellationToken);
            if (rawMatchJson is null)
            {
                continue;
            }

            var matchDto = JsonSerializer.Deserialize<MatchDto>(rawMatchJson, RiotApiJsonOptions.Default);
            var ownParticipantDto = matchDto?.Info.Participants.SingleOrDefault(p => p.Puuid == participant.Puuid);
            if (ownParticipantDto is null)
            {
                continue;
            }

            performanceSamples.Add(BuildPerformanceSample(record.Match.DurationSeconds, ownParticipantDto, matchDto!.Info.Participants, ownSeries, events));
            decisionSamples.AddRange(await LoadDecisionSamplesAsync(record.ParticipantId, cancellationToken));
        }

        if (performanceSamples.Count == 0)
        {
            logger.LogInformation("Player {PlayerId} has no analyzed matches yet — skipping profile computation.", playerId);
            return null;
        }

        var performance = PlayerPerformanceProfile.Compute(performanceSamples);
        var style = PlayerStyleProfile.Compute(decisionSamples, performance.GamesSampled, performance);
        return (performance, style);
    }

    private async Task<List<DecisionPointSample>> LoadDecisionSamplesAsync(Guid participantId, CancellationToken cancellationToken)
    {
        var decisionPoints = await decisionPointRepository.GetByParticipantIdAsync(participantId, cancellationToken);
        return decisionPoints
            .Select(dp => new DecisionPointSample { Type = dp.Type, QualityLevel = dp.Quality.Level, ObservableScore = dp.ObservableScore })
            .ToList();
    }

    private static PerformanceMatchSample BuildPerformanceSample(
        int durationSeconds, ParticipantDto own, IReadOnlyList<ParticipantDto> allParticipants,
        ParticipantFrameSeries ownSeries, IReadOnlyList<NormalizedGameEvent> events)
    {
        var teamKills = allParticipants.Where(p => p.TeamId == own.TeamId).Sum(p => p.Kills);

        var objectivesCredited = events.Count(e => IsObjectiveKillBy(e, ownSeries.ParticipantId));
        var teamObjectivesSecured = events.Count(e => IsObjectiveKillByTeam(e, ownSeries.TeamId));

        var minuteSnapshots = ownSeries.Frames
            .Select(f => new MinuteSnapshot
            {
                MinuteMark = (int)(f.Timestamp / 60_000),
                CumulativeCs = f.MinionsKilled + f.JungleMinionsKilled,
                CumulativeGold = f.TotalGold,
                CumulativeXp = f.Xp,
            })
            .ToList();

        return new PerformanceMatchSample
        {
            Win = own.Win,
            DurationSeconds = durationSeconds,
            Kills = own.Kills,
            Deaths = own.Deaths,
            Assists = own.Assists,
            TeamKills = teamKills,
            ObjectivesCredited = objectivesCredited,
            TeamObjectivesSecured = teamObjectivesSecured,
            MinuteSnapshots = minuteSnapshots,
        };
    }

    private static bool IsObjectiveKillBy(NormalizedGameEvent evt, int participantId) => evt switch
    {
        MonsterKilledEvent m => m.KillerId == participantId,
        BuildingDestroyedEvent b => b.KillerId == participantId,
        _ => false,
    };

    private static bool IsObjectiveKillByTeam(NormalizedGameEvent evt, int teamId) => evt switch
    {
        MonsterKilledEvent m => m.KillerTeamId == teamId,
        BuildingDestroyedEvent b => b.TeamId == teamId,
        _ => false,
    };
}
