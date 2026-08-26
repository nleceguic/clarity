namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// One cumulative gold/xp/CS reading at a Timeline-V5 frame boundary (Spec §8.2: ~1/minute,
/// nothing between frames is fabricated) — mirrors the shape of
/// <c>Clarity.Analysis.GameState.Models.ParticipantFrame</c> (CurrentGold+TotalGold/Xp/MinionsKilled
/// are Riot's own running totals), but Clarity.ChampionAdvisor stays a pure, Domain-only engine
/// (Spec §21.1's module graph) and never references Clarity.Analysis directly — the caller (a
/// future Worker-level orchestrator, Phase 14+) is responsible for mapping a real
/// ReconstructedTimeline into this flat shape.
/// </summary>
public sealed record MinuteSnapshot
{
    public required int MinuteMark { get; init; }
    public required int CumulativeCs { get; init; }
    public required int CumulativeGold { get; init; }
    public required int CumulativeXp { get; init; }
}

/// <summary>
/// One match's raw performance facts for a single player (Spec §18.1a source data). Kill/objective
/// counts are pre-aggregated by the caller from the reconstructed timeline's kill/monster/building
/// events (see <see cref="Clarity.ChampionAdvisor.PlayerPerformanceProfile"/> doc comment for exactly
/// which events and why) — this record itself carries only the resulting counts, keeping
/// Clarity.ChampionAdvisor free of any timeline-event type dependency.
/// </summary>
public sealed record PerformanceMatchSample
{
    public required bool Win { get; init; }
    public required int DurationSeconds { get; init; }
    public required int Kills { get; init; }
    public required int Deaths { get; init; }
    public required int Assists { get; init; }

    /// <summary>Total champion kills by the player's own team this match — the denominator for kill participation.</summary>
    public required int TeamKills { get; init; }

    /// <summary>Epic monsters + towers/inhibitors/nexus this player is the recorded killer of.</summary>
    public required int ObjectivesCredited { get; init; }

    /// <summary>Total epic monsters + structures the player's team secured this match — the denominator for objective participation.</summary>
    public required int TeamObjectivesSecured { get; init; }

    /// <summary>Chronological, ascending by <see cref="MinuteSnapshot.MinuteMark"/>.</summary>
    public required IReadOnlyList<MinuteSnapshot> MinuteSnapshots { get; init; }
}

/// <summary>Average CS/gold/XP-per-minute rate within one <see cref="GamePhase"/>.</summary>
public sealed record PhaseRates
{
    public required decimal CsPerMinute { get; init; }
    public required decimal GoldPerMinute { get; init; }
    public required decimal XpPerMinute { get; init; }
}

/// <summary>
/// Output of <see cref="Clarity.ChampionAdvisor.PlayerPerformanceProfile"/> (Spec §18.1a). Rates are
/// computed as total-delta / total-minutes across every sampled game (a weighted aggregate), not an
/// average of per-game ratios — this avoids a handful of very short games (where a phase barely
/// started) skewing the result as much as a full 30-minute game would.
/// </summary>
public sealed record PerformanceProfileResult
{
    public required int GamesSampled { get; init; }
    public required decimal WinRate { get; init; }
    public required decimal AverageKda { get; init; }
    public required decimal AverageCsPerMinute { get; init; }
    public required decimal AverageGoldPerMinute { get; init; }
    public required decimal AverageXpPerMinute { get; init; }
    public required decimal KillParticipation { get; init; }
    public required decimal ObjectiveParticipation { get; init; }
    public required IReadOnlyDictionary<GamePhase, PhaseRates> PhaseBreakdown { get; init; }
}
