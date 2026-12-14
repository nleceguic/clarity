using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Clarity's differentiating subsystem (Spec §13): what a participant could reasonably have
/// known at each timestamp, as distinct from the real game state. Covers the three Spec §13.3
/// MVP subjects: enemy jungler position/last-seen (JunglerTracker), enemy jungler summoner spell
/// availability (CooldownEstimator), and enemy ward presence near the observer (VisionModel).
///
/// Pings are deliberately never modeled anywhere in this engine. Spec §13.2: "Pings: UNAVAILABLE
/// — not exposed by any Riot API. Clarity explicitly does not simulate ping-based information
/// sharing; where ping data would materially change an evaluation, the engine falls back to
/// UNKNOWN rather than assume the player was warned." This is why, e.g., the ward-nearby subject
/// below only ever resolves OBSERVED via an actual ward-kill reveal, never via an assumed ping.
/// </summary>
public sealed class PlayerKnowledgeEngine : IPlayerKnowledgeEngine
{
    public static readonly EngineVersion CurrentEngineVersion = new(1, 0, 0);

    public const string EnemyJunglerPositionSubject = KnowledgeSubjects.EnemyJunglerPosition;
    public const string EnemyWardNearbySubject = KnowledgeSubjects.EnemyWardNearby;

    private static readonly IReadOnlyDictionary<int, SummonerSpell> SpellsById =
        Enum.GetValues<SummonerSpell>().ToDictionary(s => (int)s);

    public IReadOnlyList<KnowledgeObservation> DeriveKnowledgeStates(ReconstructedTimeline timeline, int participantId)
    {
        var observerSeries = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observerSeries is null)
        {
            return [];
        }

        var frameTimestamps = observerSeries.Frames.Select(f => f.Timestamp).OrderBy(t => t).ToList();
        return DeriveKnowledgeStates(timeline, participantId, frameTimestamps);
    }

    public IReadOnlyList<KnowledgeObservation> DeriveKnowledgeStates(
        ReconstructedTimeline timeline, int participantId, IReadOnlyList<long> queryTimestamps)
    {
        var observations = new List<KnowledgeObservation>();

        var observerSeries = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observerSeries is null)
        {
            return observations;
        }

        var teammates = timeline.ParticipantFrameSeries
            .Where(s => s.TeamId == observerSeries.TeamId && s.ParticipantId != participantId)
            .ToList();
        var enemies = timeline.ParticipantFrameSeries.Where(s => s.TeamId != observerSeries.TeamId).ToList();

        var enemyJungler = enemies.FirstOrDefault(
            s => string.Equals(s.TeamPosition, "JUNGLE", StringComparison.OrdinalIgnoreCase));

        if (enemyJungler is not null)
        {
            foreach (var timestamp in queryTimestamps)
            {
                var positionKnowledge = JunglerTracker.DeterminePositionAt(observerSeries, enemyJungler, timeline.Events, timestamp);
                observations.Add(BuildJunglerPositionObservation(timestamp, positionKnowledge));
            }

            foreach (var spellId in new[] { enemyJungler.Summoner1Id, enemyJungler.Summoner2Id })
            {
                if (!SpellsById.TryGetValue(spellId, out var spell))
                {
                    continue;
                }

                foreach (var timestamp in queryTimestamps)
                {
                    // lastCastTimestamp is always null for an opponent — Timeline-V5 has no
                    // summoner-spell-cast event (see CooldownEstimator's doc comment) — so this
                    // always resolves UNKNOWN, exactly matching Spec §13.3's worked example.
                    var spellState = CooldownEstimator.EstimateState(spell, cdrPercent: 0, lastCastTimestamp: null, timestamp);
                    observations.Add(BuildSpellObservation(timestamp, spell, spellState));
                }
            }
        }

        observations.AddRange(ComputeWardObservations(observerSeries, teammates, enemies, timeline.Events, queryTimestamps));

        return observations;
    }

    private static KnowledgeObservation BuildJunglerPositionObservation(long timestamp, JunglerTracker.PositionKnowledge knowledge)
    {
        var details = new Dictionary<string, object?>
        {
            ["region"] = knowledge.Region,
            ["lastSeenTimestamp"] = knowledge.LastSeenTimestamp,
            ["secondsAgo"] = knowledge.SecondsAgo,
        };

        return new KnowledgeObservation
        {
            Timestamp = timestamp,
            Subject = EnemyJunglerPositionSubject,
            Observation = new ObservationState(knowledge.State, InformationSource.Vision, new Confidence(1.0m)),
            Details = details,
        };
    }

    private static KnowledgeObservation BuildSpellObservation(long timestamp, SummonerSpell spell, CooldownEstimator.SpellState spellState)
    {
        var source = spellState.State == KnowledgeState.Unknown ? InformationSource.Vision : InformationSource.Inference;
        var confidence = spellState.State == KnowledgeState.Unknown ? 1.0m : 0.6m;

        return new KnowledgeObservation
        {
            Timestamp = timestamp,
            Subject = KnowledgeSubjects.EnemyJunglerSpell(spell.ToString()),
            Observation = new ObservationState(spellState.State, source, new Confidence(confidence)),
            Details = new Dictionary<string, object?>
            {
                ["spell"] = spell.ToString(),
                ["secondsUntilReady"] = spellState.SecondsUntilReady,
            },
        };
    }

    private static IEnumerable<KnowledgeObservation> ComputeWardObservations(
        ParticipantFrameSeries observerSeries,
        IReadOnlyList<ParticipantFrameSeries> teammates,
        IReadOnlyList<ParticipantFrameSeries> enemies,
        IReadOnlyList<NormalizedGameEvent> events,
        IReadOnlyList<long> queryTimestamps)
    {
        var enemyById = enemies.ToDictionary(e => e.ParticipantId);
        var wardPlacements = events.OfType<WardPlacedEvent>()
            .Where(e => enemyById.ContainsKey(e.CreatorId))
            .ToList();

        if (wardPlacements.Count == 0)
        {
            yield break;
        }

        var wardKills = events.OfType<WardKilledEvent>().ToList();
        var friendlyIds = new HashSet<int> { observerSeries.ParticipantId };
        foreach (var teammate in teammates)
        {
            friendlyIds.Add(teammate.ParticipantId);
        }

        foreach (var timestamp in queryTimestamps)
        {
            var observerFrame = observerSeries.Frames.LastOrDefault(f => f.Timestamp <= timestamp && f.Position is not null);
            if (observerFrame?.Position is null)
            {
                continue;
            }

            var nearbyPlacements = wardPlacements
                .Where(placement => placement.Timestamp <= timestamp)
                .Where(placement =>
                {
                    var creator = enemyById[placement.CreatorId];
                    var wardPosition = VisionModel.EstimateWardPosition(creator, placement.Timestamp);
                    return wardPosition is not null &&
                        VisionModel.Distance(wardPosition, observerFrame.Position!) <= VisionModel.ProximityRadiusUnits;
                })
                .ToList();

            if (nearbyPlacements.Count == 0)
            {
                continue;
            }

            var anyUnrevealed = nearbyPlacements.Any(
                placement => !IsRevealedBy(placement, wardKills, friendlyIds, observerSeries.ParticipantId, timestamp));
            var state = anyUnrevealed ? KnowledgeState.Unknown : KnowledgeState.Observed;

            yield return new KnowledgeObservation
            {
                Timestamp = timestamp,
                Subject = EnemyWardNearbySubject,
                Observation = new ObservationState(state, InformationSource.Vision, new Confidence(1.0m)),
                Details = new Dictionary<string, object?> { ["nearbyWardCount"] = nearbyPlacements.Count },
            };
        }
    }

    /// <summary>
    /// An enemy ward is invisible through fog of war by design — the only way the observer's team
    /// learns it existed is by killing it (there is no other reveal mechanism Timeline data can
    /// express, and pings are never simulated here per Spec §13.2). A teammate's kill only counts
    /// once the communication-latency window (TeammateInformationModel) has elapsed.
    /// </summary>
    private static bool IsRevealedBy(
        WardPlacedEvent placement,
        IReadOnlyList<WardKilledEvent> wardKills,
        HashSet<int> friendlyIds,
        int observerParticipantId,
        long queryTimestamp)
    {
        foreach (var kill in wardKills)
        {
            if (kill.WardType != placement.WardType || kill.Timestamp < placement.Timestamp)
            {
                continue;
            }

            if (!friendlyIds.Contains(kill.KillerId))
            {
                continue;
            }

            var creditableAt = kill.KillerId == observerParticipantId
                ? kill.Timestamp
                : TeammateInformationModel.EarliestCreditableTimestamp(kill.Timestamp);

            if (creditableAt <= queryTimestamp)
            {
                return true;
            }
        }

        return false;
    }
}
