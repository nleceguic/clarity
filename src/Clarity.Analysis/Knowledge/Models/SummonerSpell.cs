namespace Clarity.Analysis.Knowledge.Models;

/// <summary>The 9 summoner spells this phase tracks cooldowns for. Riot's numeric spell IDs are stable, long-standing identifiers (unlikely to change across patches).</summary>
public enum SummonerSpell
{
    Cleanse = 1,
    Exhaust = 3,
    Flash = 4,
    Ghost = 6,
    Heal = 7,
    Smite = 11,
    Teleport = 12,
    Ignite = 14,
    Barrier = 21,
}
