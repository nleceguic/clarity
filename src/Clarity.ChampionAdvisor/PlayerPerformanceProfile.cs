using Clarity.ChampionAdvisor.Models;

namespace Clarity.ChampionAdvisor;

/// <summary>
/// Computes the raw statistical performance profile (Spec §18.1a): winrate, KDA, CS/gold/XP per
/// minute, kill/objective participation, split by game phase. Pure engine — takes pre-aggregated
/// per-match facts as input (caller does timeline/event extraction, matching the "pure engine,
/// caller supplies pre-fetched/computed data" split used by every prior Clarity.Analysis engine),
/// never touches persistence or raw Timeline JSON itself.
///
/// Kill/objective participation and KDA are only as good as the caller's counts: this phase does not
/// wire a real caller (that is Phase 14+'s job, once the API/orchestration layer exists), so these
/// numbers are exercised here only via test fixtures built directly from the exact shape a real
/// ReconstructedTimeline (kills/monster-kills/building-kills events, Spec §8.2) would produce.
/// </summary>
public static class PlayerPerformanceProfile
{
    /// <summary>Minute mark at which "early game" ends and "mid game" begins (Clarity's own operational boundary — see <see cref="GamePhase"/>).</summary>
    public const int EarlyGameEndMinute = 14;

    /// <summary>Minute mark at which "mid game" ends and "late game" begins.</summary>
    public const int MidGameEndMinute = 25;

    public static PerformanceProfileResult Compute(IReadOnlyList<PerformanceMatchSample> samples)
    {
        if (samples.Count == 0)
        {
            return new PerformanceProfileResult
            {
                GamesSampled = 0,
                WinRate = 0m,
                AverageKda = 0m,
                AverageCsPerMinute = 0m,
                AverageGoldPerMinute = 0m,
                AverageXpPerMinute = 0m,
                KillParticipation = 0m,
                ObjectiveParticipation = 0m,
                PhaseBreakdown = new Dictionary<GamePhase, PhaseRates>
                {
                    [GamePhase.Early] = new PhaseRates { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
                    [GamePhase.Mid] = new PhaseRates { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
                    [GamePhase.Late] = new PhaseRates { CsPerMinute = 0m, GoldPerMinute = 0m, XpPerMinute = 0m },
                },
            };
        }

        var wins = samples.Count(s => s.Win);
        var totalKills = samples.Sum(s => s.Kills);
        var totalDeaths = samples.Sum(s => s.Deaths);
        var totalAssists = samples.Sum(s => s.Assists);
        var totalTeamKills = samples.Sum(s => s.TeamKills);
        var totalObjectivesCredited = samples.Sum(s => s.ObjectivesCredited);
        var totalTeamObjectivesSecured = samples.Sum(s => s.TeamObjectivesSecured);
        var totalMinutes = samples.Sum(s => s.DurationSeconds) / 60m;
        var totalFinalCs = samples.Sum(s => LastValueAtOrBefore(s.MinuteSnapshots, int.MaxValue, snap => snap.CumulativeCs));
        var totalFinalGold = samples.Sum(s => LastValueAtOrBefore(s.MinuteSnapshots, int.MaxValue, snap => snap.CumulativeGold));
        var totalFinalXp = samples.Sum(s => LastValueAtOrBefore(s.MinuteSnapshots, int.MaxValue, snap => snap.CumulativeXp));

        return new PerformanceProfileResult
        {
            GamesSampled = samples.Count,
            WinRate = (decimal)wins / samples.Count,
            AverageKda = totalDeaths == 0 ? totalKills + totalAssists : (decimal)(totalKills + totalAssists) / totalDeaths,
            AverageCsPerMinute = totalMinutes == 0m ? 0m : totalFinalCs / totalMinutes,
            AverageGoldPerMinute = totalMinutes == 0m ? 0m : totalFinalGold / totalMinutes,
            AverageXpPerMinute = totalMinutes == 0m ? 0m : totalFinalXp / totalMinutes,
            KillParticipation = totalTeamKills == 0 ? 0m : (decimal)(totalKills + totalAssists) / totalTeamKills,
            ObjectiveParticipation = totalTeamObjectivesSecured == 0 ? 0m : (decimal)totalObjectivesCredited / totalTeamObjectivesSecured,
            PhaseBreakdown = new Dictionary<GamePhase, PhaseRates>
            {
                [GamePhase.Early] = ComputePhaseRates(samples, 0, EarlyGameEndMinute),
                [GamePhase.Mid] = ComputePhaseRates(samples, EarlyGameEndMinute, MidGameEndMinute),
                [GamePhase.Late] = ComputePhaseRates(samples, MidGameEndMinute, int.MaxValue),
            },
        };
    }

    private static PhaseRates ComputePhaseRates(IReadOnlyList<PerformanceMatchSample> samples, int phaseStartMinute, int phaseEndMinuteExclusiveBoundary)
    {
        decimal csDelta = 0m, goldDelta = 0m, xpDelta = 0m, minutesInPhase = 0m;

        foreach (var sample in samples)
        {
            var matchDurationMinutes = sample.DurationSeconds / 60m;
            if (matchDurationMinutes <= phaseStartMinute)
            {
                continue;
            }

            var effectivePhaseEnd = Math.Min(phaseEndMinuteExclusiveBoundary, (int)matchDurationMinutes);
            var minutesThisGame = effectivePhaseEnd - phaseStartMinute;
            if (minutesThisGame <= 0)
            {
                continue;
            }

            var startCs = LastValueAtOrBefore(sample.MinuteSnapshots, phaseStartMinute, s => s.CumulativeCs);
            var endCs = LastValueAtOrBefore(sample.MinuteSnapshots, effectivePhaseEnd, s => s.CumulativeCs);
            var startGold = LastValueAtOrBefore(sample.MinuteSnapshots, phaseStartMinute, s => s.CumulativeGold);
            var endGold = LastValueAtOrBefore(sample.MinuteSnapshots, effectivePhaseEnd, s => s.CumulativeGold);
            var startXp = LastValueAtOrBefore(sample.MinuteSnapshots, phaseStartMinute, s => s.CumulativeXp);
            var endXp = LastValueAtOrBefore(sample.MinuteSnapshots, effectivePhaseEnd, s => s.CumulativeXp);

            csDelta += endCs - startCs;
            goldDelta += endGold - startGold;
            xpDelta += endXp - startXp;
            minutesInPhase += minutesThisGame;
        }

        return new PhaseRates
        {
            CsPerMinute = minutesInPhase == 0m ? 0m : csDelta / minutesInPhase,
            GoldPerMinute = minutesInPhase == 0m ? 0m : goldDelta / minutesInPhase,
            XpPerMinute = minutesInPhase == 0m ? 0m : xpDelta / minutesInPhase,
        };
    }

    private static int LastValueAtOrBefore(IReadOnlyList<MinuteSnapshot> snapshots, int minuteMark, Func<MinuteSnapshot, int> selector)
    {
        var candidate = snapshots.LastOrDefault(s => s.MinuteMark <= minuteMark);
        return candidate is null ? 0 : selector(candidate);
    }
}
