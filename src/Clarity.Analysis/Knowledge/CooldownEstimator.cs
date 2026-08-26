using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Enums;

namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Summoner spell cooldown estimation only, per Spec §13.2 ("Cooldown tracking: summoner spell /
/// ultimate usage timestamps + known cooldown tables → an ESTIMATED 'should be up / should be
/// down' state, never asserted as certain because of CDR itemization uncertainty").
///
/// Champion ultimate cooldown tracking is explicitly OUT OF SCOPE for this phase — it requires a
/// large, patch-versioned per-champion cooldown dataset (ideally Data Dragon-sourced) that's
/// beyond MVP. TODO(Phase 8+/future): add ultimate cooldown tracking once that dataset exists.
///
/// Base cooldowns below are approximate, patch-versioned values, not sourced from a live Data
/// Dragon call this phase — reasonable current-era defaults, documented as tunable.
/// </summary>
public static class CooldownEstimator
{
    private static readonly IReadOnlyDictionary<SummonerSpell, int> BaseCooldownSeconds = new Dictionary<SummonerSpell, int>
    {
        [SummonerSpell.Flash] = 300,
        [SummonerSpell.Ignite] = 180,
        [SummonerSpell.Smite] = 90,
        [SummonerSpell.Exhaust] = 210,
        [SummonerSpell.Teleport] = 360,
        [SummonerSpell.Heal] = 240,
        [SummonerSpell.Barrier] = 180,
        [SummonerSpell.Cleanse] = 210,
        [SummonerSpell.Ghost] = 180,
    };

    public readonly record struct SpellState(KnowledgeState State, int? SecondsUntilReady);

    /// <summary>
    /// <paramref name="lastCastTimestamp"/> is null whenever no cast was ever witnessed — which,
    /// per Riot's real Timeline-V5 schema, is *always* the case for an opponent (there is no
    /// summoner-spell-cast event type; verified against Phase 4's modeled event taxonomy and
    /// Riot's documented Timeline event types). That's precisely why Spec §13.3's worked example
    /// resolves "Enemy Flash: UNKNOWN" — not an approximation, the only honest answer available.
    /// </summary>
    public static SpellState EstimateState(
        SummonerSpell spell, double cdrPercent, long? lastCastTimestamp, long queryTimestamp)
    {
        if (lastCastTimestamp is null)
        {
            return new SpellState(KnowledgeState.Unknown, null);
        }

        var effectiveCooldownSeconds = BaseCooldownSeconds[spell] * (1 - (cdrPercent / 100.0));
        var elapsedSeconds = (queryTimestamp - lastCastTimestamp.Value) / 1000.0;

        if (elapsedSeconds >= effectiveCooldownSeconds)
        {
            return new SpellState(KnowledgeState.Inferred, 0);
        }

        var remaining = (int)Math.Ceiling(effectiveCooldownSeconds - elapsedSeconds);
        return new SpellState(KnowledgeState.Inferred, remaining);
    }
}
