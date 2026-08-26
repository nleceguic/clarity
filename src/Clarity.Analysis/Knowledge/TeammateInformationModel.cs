namespace Clarity.Analysis.Knowledge;

/// <summary>
/// Spec §13.2's conservative teammate-sharing rule: "Clarity only credits a player with
/// teammate-shared knowledge when a teammate had direct vision AND enough time has passed for
/// plausible communication (a fixed, documented latency assumption, tunable per confidence
/// testing in Section 25)."
/// </summary>
public static class TeammateInformationModel
{
    /// <summary>
    /// Fixed communication-latency assumption. Spec §30 Open Question 1 explicitly flags this
    /// exact value as needing future empirical/confidence tuning — 2.5s is a reasonable MVP
    /// default (roughly "read a ping/chat message and register it"), not a measured constant.
    /// </summary>
    public const double TeammateInformationLatencySeconds = 2.5;

    /// <summary>
    /// The earliest timestamp at which the observer can plausibly be credited with a teammate's
    /// direct sighting made at <paramref name="teammateSightingTimestamp"/> — never before the
    /// latency has elapsed.
    /// </summary>
    public static long EarliestCreditableTimestamp(long teammateSightingTimestamp) =>
        teammateSightingTimestamp + (long)(TeammateInformationLatencySeconds * 1000);

    /// <summary>True if a teammate's sighting at <paramref name="teammateSightingTimestamp"/> could plausibly be known to the observer by <paramref name="queryTimestamp"/>.</summary>
    public static bool IsCreditableAt(long teammateSightingTimestamp, long queryTimestamp) =>
        queryTimestamp >= EarliestCreditableTimestamp(teammateSightingTimestamp);
}
