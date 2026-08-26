using Clarity.Analysis.Decisions.Models;
using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.GameState.Models.Events;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Decisions;

/// <summary>
/// Detection heuristic: a CONVERSION_OF_ADVANTAGE candidate requires two DIFFERENT-category gains for
/// the observer's team, correlated by time — a "trigger" gain (a kill, an epic objective, or a tower)
/// followed by a "conversion" gain of a DIFFERENT category within <see cref="ConversionWindowMs"/>
/// that the observer P personally participated in. Per the spec's explicit instruction ("do not
/// classify the original successful action itself as the conversion — the conversion is the subsequent
/// strategic decision"), the candidate is anchored at the CONVERSION event, never the trigger, and the
/// trigger does not need P's own involvement (a teammate's kill elsewhere can still open the window
/// P then converts) — only the conversion action itself needs to be something P did.
///
/// Decision window: starts at the trigger gain; ends at the first differently-categorized gain P
/// participates in within the window; anchored at P's frame at-or-before that conversion event.
///
/// Evidence required: two real, differently-categorized events (kill→objective, kill→tower,
/// objective→kill, objective→tower, tower→kill, tower→objective — same-category chains, e.g. kill→kill,
/// are deliberately NOT evidence of "converting" anything, just continued skirmishing already covered
/// by Gank/Countergank/Dive/Chase), within the time window, with P demonstrably involved in the second.
///
/// What prevents detection: no second, differently-categorized gain within the window; P not involved
/// in the second gain; the resolved anchor timestamp already claimed by a more specific detector (via
/// <paramref name="excludedTimestamps"/>, the same coordination mechanism as
/// <see cref="RotationPathingDetector"/> and <see cref="TempoDecisionDetector"/> — Conversion-of-
/// Advantage is, like Tempo, one of the broadest Phase 9b types).
/// </summary>
public static class ConversionOfAdvantageDetector
{
    public const long ConversionWindowMs = 90_000;

    private enum GainCategory
    {
        Kill,
        Objective,
        Tower,
    }

    private sealed record GainEvent(GainCategory Category, long Timestamp, Position Position, bool ObserverInvolved, string Description);

    public static IReadOnlyList<DetectedDecisionPoint> Detect(
        ReconstructedTimeline timeline, int participantId, IReadOnlySet<long> excludedTimestamps)
    {
        var observer = timeline.ParticipantFrameSeries.SingleOrDefault(s => s.ParticipantId == participantId);
        if (observer is null)
        {
            return [];
        }

        var seriesById = timeline.ParticipantFrameSeries.ToDictionary(s => s.ParticipantId);
        var gains = CollectTeamGains(timeline, observer.TeamId, participantId, seriesById);
        var results = new List<DetectedDecisionPoint>();

        for (var i = 0; i < gains.Count; i++)
        {
            var trigger = gains[i];
            var conversion = gains
                .Skip(i + 1)
                .FirstOrDefault(g => g.Category != trigger.Category && g.ObserverInvolved && g.Timestamp - trigger.Timestamp <= ConversionWindowMs);
            if (conversion is null)
            {
                continue;
            }

            var observerFrame = observer.Frames.LastOrDefault(f => f.Timestamp <= conversion.Timestamp && f.Position is not null);
            if (observerFrame?.Position is null || excludedTimestamps.Contains(observerFrame.Timestamp))
            {
                continue;
            }

            results.Add(new DetectedDecisionPoint
            {
                Type = DecisionPointType.ConversionOfAdvantage,
                TimestampMs = observerFrame.Timestamp,
                ActionDescription = $"Converted {trigger.Category} advantage into {conversion.Category} ({conversion.Description})",
                Details = new Dictionary<string, object?>
                {
                    ["triggerTimestamp"] = trigger.Timestamp,
                    ["triggerCategory"] = trigger.Category.ToString(),
                    ["conversionTimestamp"] = conversion.Timestamp,
                    ["conversionCategory"] = conversion.Category.ToString(),
                },
            });
        }

        return results;
    }

    private static List<GainEvent> CollectTeamGains(
        ReconstructedTimeline timeline, int teamId, int participantId, IReadOnlyDictionary<int, ParticipantFrameSeries> seriesById)
    {
        var gains = new List<GainEvent>();

        foreach (var kill in timeline.Events.OfType<ChampionKillEvent>())
        {
            if (!seriesById.TryGetValue(kill.KillerId, out var killerSeries) || killerSeries.TeamId != teamId)
            {
                continue;
            }

            var involved = kill.KillerId == participantId || kill.AssistingParticipantIds.Contains(participantId);
            var victimName = seriesById.TryGetValue(kill.VictimId, out var v) ? v.ChampionName : "an enemy";
            gains.Add(new GainEvent(GainCategory.Kill, kill.Timestamp, kill.Position, involved, victimName));
        }

        foreach (var monster in timeline.Events.OfType<MonsterKilledEvent>())
        {
            if (monster.KillerTeamId != teamId)
            {
                continue;
            }

            gains.Add(new GainEvent(GainCategory.Objective, monster.Timestamp, monster.Position, monster.KillerId == participantId, monster.MonsterType));
        }

        foreach (var tower in timeline.Events.OfType<BuildingDestroyedEvent>())
        {
            if (tower.TeamId == teamId)
            {
                continue; // TeamId on a BuildingDestroyedEvent is the team that OWNED the destroyed building — the opposing team scored the gain
            }

            var involved = tower.KillerId == participantId || tower.AssistingParticipantIds.Contains(participantId);
            gains.Add(new GainEvent(GainCategory.Tower, tower.Timestamp, tower.Position, involved, tower.BuildingType));
        }

        return gains.OrderBy(g => g.Timestamp).ToList();
    }
}
