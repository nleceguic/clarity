namespace Clarity.ChampionAdvisor.Models;

/// <summary>
/// Coarse game-phase split for the performance profile (Spec §18.1a). Boundaries are Clarity's own
/// operational definition (the spec does not pin down exact minute cutoffs): Early ends at the
/// jungle item / first-back power-spike window, Late begins around when most teams have completed
/// their first full mythic/legendary item and objectives start deciding games.
/// </summary>
public enum GamePhase
{
    Early,
    Mid,
    Late
}
