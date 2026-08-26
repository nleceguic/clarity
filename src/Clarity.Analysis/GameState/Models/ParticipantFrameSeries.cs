namespace Clarity.Analysis.GameState.Models;

/// <summary>One participant's full chronological frame history for a match, enriched with identity pulled from the match JSON (champion/team) so later engines never need to re-touch raw JSON.</summary>
public sealed record ParticipantFrameSeries
{
    public required int ParticipantId { get; init; }
    public required string Puuid { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required int TeamId { get; init; }

    /// <summary>Riot's own server-computed lane/role classification (e.g. "TOP", "JUNGLE", "MIDDLE", "BOTTOM", "UTILITY") — used by the Knowledge Engine (Phase 8) to identify the enemy jungler without re-deriving role heuristically.</summary>
    public required string TeamPosition { get; init; }

    /// <summary>Riot summoner spell IDs (e.g. 4 = Flash) — used by the Knowledge Engine (Phase 8) to name which spell an "UNKNOWN"/estimated cooldown observation is about.</summary>
    public required int Summoner1Id { get; init; }
    public required int Summoner2Id { get; init; }

    public required IReadOnlyList<ParticipantFrame> Frames { get; init; }
}
