namespace Clarity.Contracts.Matches;

/// <summary>
/// What the player could know at a decision point's timestamp (Spec §13), read from persisted
/// knowledge rows. <see cref="IsAvailable"/> false means no knowledge was persisted for that exact
/// timestamp (<see cref="UnavailableReason"/> is a code, not prose) — never the same as a subject's
/// state being <c>Unknown</c>, which means the player could not have known it.
/// </summary>
public sealed record KnowledgeSnapshotResponse(
    long TimestampMs,
    bool IsAvailable,
    string? UnavailableReason,
    EnemyJunglerKnowledgeResponse? EnemyJungler,
    IReadOnlyList<SummonerSpellKnowledgeResponse> EnemySummonerSpells,
    IReadOnlyList<KnowledgeObservationResponse> Observations);

/// <summary>
/// <see cref="State"/> is a KnowledgeState member (Observed / LastKnown / Inferred / Unknown).
/// <see cref="ObservationId"/>, <see cref="Source"/> and <see cref="Confidence"/> are null only when
/// no enemy jungler could be identified for the match, in which case <see cref="State"/> is Unknown.
/// <see cref="LastSeenRegion"/> is a region code: BASE, MID_LANE, TOP_LANE or BOTTOM_LANE (the last two are map
/// sides). Rows written before knowledge engine 1.1.0 may still say RIVER, which then meant the mid diagonal.
/// </summary>
public sealed record EnemyJunglerKnowledgeResponse(
    Guid? ObservationId,
    string State,
    string? Source,
    decimal? Confidence,
    long? LastSeenTimestampMs,
    string? LastSeenRegion,
    long? SecondsSinceLastSeen);

/// <summary>Estimated availability of one enemy jungler summoner spell. <see cref="SecondsUntilReady"/> is null whenever <see cref="State"/> is Unknown.</summary>
public sealed record SummonerSpellKnowledgeResponse(
    Guid ObservationId,
    string Spell,
    string State,
    string Source,
    decimal Confidence,
    int? SecondsUntilReady);

/// <summary>One persisted knowledge row, most relevant first. <see cref="Source"/> is an InformationSource member.</summary>
public sealed record KnowledgeObservationResponse(
    Guid Id,
    string Subject,
    string State,
    string Source,
    decimal Confidence);
