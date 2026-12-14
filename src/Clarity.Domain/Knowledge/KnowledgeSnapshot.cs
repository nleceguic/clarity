using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Knowledge;

/// <summary>
/// What the player could know at one decision point's timestamp (Spec §13), read back from persisted
/// <see cref="Entities.PlayerKnowledgeState"/> rows. Structured only: no prose.
///
/// <see cref="IsAvailable"/> is false when no knowledge row exists at that exact timestamp (e.g. the
/// match was analyzed before decision timestamps were persisted). That is "not computed", which is
/// deliberately distinct from <see cref="KnowledgeState.Unknown"/> ("the player could not know").
/// </summary>
public sealed record KnowledgeSnapshot(
    long TimestampMs,
    bool IsAvailable,
    string? UnavailableReason,
    JunglerKnowledge? EnemyJungler,
    IReadOnlyList<SpellKnowledge> EnemySummonerSpells,
    IReadOnlyList<KnowledgeSnapshotObservation> Observations)
{
    public const string NoKnowledgeStatesPersisted = "NoKnowledgeStatesPersisted";

    public static KnowledgeSnapshot Unavailable(long timestampMs) =>
        new(timestampMs, false, NoKnowledgeStatesPersisted, null, [], []);
}

/// <summary>
/// Enemy jungler position knowledge. <see cref="ObservationId"/>, <see cref="Source"/> and
/// <see cref="Confidence"/> are null only when knowledge rows exist at this timestamp but none for
/// the jungler (no enemy jungler could be identified); <see cref="State"/> is then Unknown.
/// </summary>
public sealed record JunglerKnowledge(
    Guid? ObservationId,
    KnowledgeState State,
    InformationSource? Source,
    Confidence? Confidence,
    long? LastSeenTimestampMs,
    string? LastSeenRegion,
    long? SecondsSinceLastSeen);

/// <summary>Estimated availability of one enemy-jungler summoner spell (CooldownEstimator). <see cref="SecondsUntilReady"/> is null whenever the state is Unknown.</summary>
public sealed record SpellKnowledge(
    Guid ObservationId,
    string Spell,
    KnowledgeState State,
    InformationSource Source,
    Confidence Confidence,
    int? SecondsUntilReady);

/// <summary>One persisted knowledge row; <see cref="Id"/> is the row id, citable by the AI Coach.</summary>
public sealed record KnowledgeSnapshotObservation(
    Guid Id,
    string Subject,
    KnowledgeState State,
    InformationSource Source,
    Confidence Confidence);
