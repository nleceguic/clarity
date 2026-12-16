using System.Text.Json;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Api.Localization;
using Clarity.Contracts.Matches;
using Clarity.Domain.Entities;
using Clarity.Domain.Knowledge;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Clarity.Api.Controllers;

[ApiController]
[Route("api/v1/matches")]
public sealed class MatchesController(
    IMatchRepository matchRepository,
    IAccountRepository accountRepository,
    IParticipantRepository participantRepository,
    IReconstructedTimelineRepository reconstructedTimelineRepository,
    IDecisionPointRepository decisionPointRepository,
    IInsightRepository insightRepository,
    IPlayerKnowledgeStateRepository knowledgeStateRepository) : ClarityControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MatchSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMatches(CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var records = await matchRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        var qualityByParticipant = await decisionPointRepository.GetQualitySummariesAsync(
            records.Select(r => r.ParticipantId).ToList(), cancellationToken);
        var response = records
            .Select(r => ToMatchSummaryResponse(r, qualityByParticipant.GetValueOrDefault(r.ParticipantId)))
            .ToList();

        return Ok(response);
    }

    private static MatchSummaryResponse ToMatchSummaryResponse(PlayerMatchRecord record, DecisionQualitySummary? quality) =>
        new(record.Match.Id, record.Match.RiotMatchId, record.Match.GameStartUtc, record.Match.DurationSeconds,
            record.Match.QueueId, record.ChampionId, record.ChampionName, record.Role.ToString(), record.Win,
            quality?.DecisionCount,
            quality?.CountByLevel.OrderBy(c => c.Key).Select(c => new QualityLevelCountResponse(c.Key.ToString(), c.Value)).ToList() ?? [],
            quality?.MeanConfidence is { } confidence ? Math.Round(confidence, 2) : null);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetMatch(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var (match, participant) = await ResolveOwnedMatchAsync(id, playerId, cancellationToken);
        if (match is null)
        {
            return MatchNotFound(id);
        }

        if (participant is null)
        {
            return NotYourMatch(id);
        }

        return Ok(new MatchDetailResponse(
            match.Id, match.RiotMatchId, match.GameVersion, match.GameStartUtc, match.DurationSeconds,
            match.QueueId, participant.Id, participant.ChampionId, participant.ChampionName, participant.TeamId, participant.Role.ToString(), participant.Win));
    }

    [HttpGet("{id:guid}/timeline")]
    public async Task<IActionResult> GetTimeline(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var (match, participant) = await ResolveOwnedMatchAsync(id, playerId, cancellationToken);
        if (match is null)
        {
            return MatchNotFound(id);
        }

        if (participant is null)
        {
            return NotYourMatch(id);
        }

        var reconstructed = await reconstructedTimelineRepository.GetByMatchIdAsync(id, cancellationToken);
        if (reconstructed is null)
        {
            return Ok(new TimelineResponse(false, Messages.TimelineNotReconstructed(GetLocale()), null, null, null));
        }

        var series = JsonSerializer.Deserialize<IReadOnlyList<ParticipantFrameSeries>>(
            reconstructed.ParticipantFramesJson, GameStateJsonOptions.Default) ?? [];
        var events = JsonSerializer.Deserialize<IReadOnlyList<NormalizedGameEvent>>(
            reconstructed.NormalizedEventsJson, GameStateJsonOptions.Default) ?? [];

        var seriesResponse = series
            .Select(s => new ParticipantFrameSeriesResponse(
                s.ParticipantId, s.ChampionId, s.ChampionName, s.TeamId, s.TeamPosition,
                s.Frames
                    .Select(f => new ParticipantFrameResponse(f.Timestamp, f.CurrentGold, f.TotalGold, f.Level, f.Xp, f.MinionsKilled, f.JungleMinionsKilled))
                    .ToList()))
            .ToList();

        var eventsResponse = events.Select(ToEventResponse).ToList();

        return Ok(new TimelineResponse(true, null, reconstructed.EngineVersion, seriesResponse, eventsResponse));
    }

    [HttpGet("{id:guid}/decisions")]
    [ProducesResponseType<IReadOnlyList<DecisionPointResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDecisions(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var (match, participant) = await ResolveOwnedMatchAsync(id, playerId, cancellationToken);
        if (match is null)
        {
            return MatchNotFound(id);
        }

        if (participant is null)
        {
            return NotYourMatch(id);
        }

        var aggregates = await decisionPointRepository.GetAggregatesByParticipantIdAsync(participant.Id, cancellationToken);
        var knowledgeRows = await knowledgeStateRepository.GetByParticipantAtTimestampsAsync(
            participant.Id, aggregates.Select(a => a.DecisionPoint.TimestampMs).ToList(), cancellationToken);
        var rowsByTimestamp = knowledgeRows.ToLookup(r => r.TimestampMs);

        var response = aggregates
            .Select(a => ToDecisionPointResponse(
                a, KnowledgeSnapshotBuilder.Build(a.DecisionPoint.TimestampMs, rowsByTimestamp[a.DecisionPoint.TimestampMs])))
            .ToList();
        return Ok(response);
    }

    [HttpGet("{id:guid}/insights")]
    public async Task<IActionResult> GetInsights(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCallerPlayerId(out var playerId))
        {
            return Unauthenticated();
        }

        var (match, participant) = await ResolveOwnedMatchAsync(id, playerId, cancellationToken);
        if (match is null)
        {
            return MatchNotFound(id);
        }

        if (participant is null)
        {
            return NotYourMatch(id);
        }

        var insights = await insightRepository.GetByParticipantIdAsync(participant.Id, cancellationToken);
        var response = insights
            .Select(i => new InsightResponse(i.Id, i.Summary, i.Classification.ToString(), i.Confidence.Value, i.CreatedAtUtc))
            .ToList();

        return Ok(response);
    }

    /// <summary>Resolves ownership for every match sub-resource endpoint: null match means 404, non-null match with a null participant means the match exists but the caller wasn't in it (403).</summary>
    private async Task<(Match? Match, Participant? Participant)> ResolveOwnedMatchAsync(Guid matchId, Guid playerId, CancellationToken cancellationToken)
    {
        var match = await matchRepository.GetByIdAsync(matchId, cancellationToken);
        if (match is null)
        {
            return (null, null);
        }

        var accountIds = (await accountRepository.GetAllByPlayerIdAsync(playerId, cancellationToken))
            .Select(a => a.Id)
            .ToHashSet();

        var participants = await participantRepository.GetByMatchIdAsync(matchId, cancellationToken);
        var mine = participants.SingleOrDefault(p => accountIds.Contains(p.AccountId));

        return (match, mine);
    }

    private IActionResult MatchNotFound(Guid id) =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "Match not found", detail: $"No match found with id '{id}'.");

    private IActionResult NotYourMatch(Guid id) =>
        Problem(statusCode: StatusCodes.Status403Forbidden, title: "Not your match", detail: $"Match '{id}' exists, but none of your linked accounts participated in it.");

    private static DecisionPointResponse ToDecisionPointResponse(DecisionPointAggregate aggregate, KnowledgeSnapshot knowledge)
    {
        var decisionPoint = aggregate.DecisionPoint;
        return new DecisionPointResponse(
            decisionPoint.Id,
            decisionPoint.TimestampMs,
            decisionPoint.Type.ToString(),
            decisionPoint.ObservableScore.Value,
            decisionPoint.Confidence.Value,
            decisionPoint.TrueStateScore.Value,
            decisionPoint.Confidence.Value,
            decisionPoint.Quality.Level.ToString(),
            decisionPoint.Quality.Confidence.Value,
            aggregate.Decision is null ? null : new ActionResponse(aggregate.Decision.ActionDescription, aggregate.Decision.ActionTimestampMs),
            aggregate.Alternatives.Select(a => new AlternativeResponse(a.Description, a.CounterfactualValue, a.Confidence.Value)).ToList(),
            aggregate.Errors.Select(e => new DecisionErrorResponse(e.TaxonomyCode.ToString(), e.Severity, e.ProbableCause, e.Confidence.Value)).ToList(),
            aggregate.Strengths.Select(s => new DecisionStrengthResponse(s.Category, s.Confidence.Value)).ToList(),
            ToKnowledgeSnapshotResponse(knowledge));
    }

    private static KnowledgeSnapshotResponse ToKnowledgeSnapshotResponse(KnowledgeSnapshot snapshot) => new(
        snapshot.TimestampMs,
        snapshot.IsAvailable,
        snapshot.UnavailableReason,
        snapshot.EnemyJungler is { } jungler
            ? new EnemyJunglerKnowledgeResponse(
                jungler.ObservationId, jungler.State.ToString(), jungler.Source?.ToString(), jungler.Confidence?.Value,
                jungler.LastSeenTimestampMs, jungler.LastSeenRegion, jungler.SecondsSinceLastSeen)
            : null,
        snapshot.EnemySummonerSpells
            .Select(s => new SummonerSpellKnowledgeResponse(
                s.ObservationId, s.Spell, s.State.ToString(), s.Source.ToString(), s.Confidence.Value, s.SecondsUntilReady))
            .ToList(),
        snapshot.Observations
            .Select(o => new KnowledgeObservationResponse(o.Id, o.Subject, o.State.ToString(), o.Source.ToString(), o.Confidence.Value))
            .ToList());

    /// <summary>
    /// Re-serializes one already-typed normalized event by its concrete runtime type — this
    /// deliberately bypasses <see cref="NormalizedGameEventJsonConverter"/> (which only activates for
    /// the abstract base type), producing a flat property bag with no discriminator wrapper, which is
    /// exactly the generic "Details" shape <see cref="TimelineEventResponse"/> wants.
    /// </summary>
    private static TimelineEventResponse ToEventResponse(NormalizedGameEvent gameEvent)
    {
        var element = JsonSerializer.SerializeToElement(gameEvent, gameEvent.GetType(), GameStateJsonOptions.Default);
        var details = new Dictionary<string, object?>();
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals("timestamp") || property.NameEquals("type"))
            {
                continue;
            }

            details[property.Name] = ToPlainValue(property.Value);
        }

        return new TimelineEventResponse(gameEvent.Timestamp, gameEvent.Type, details);
    }

    private static object? ToPlainValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetInt64(out var longValue) ? longValue : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Array => element.EnumerateArray().Select(ToPlainValue).ToList(),
        JsonValueKind.Object => element.EnumerateObject().ToDictionary(p => p.Name, p => ToPlainValue(p.Value)),
        _ => null,
    };
}
