namespace Clarity.Analysis.GameState.Raw;

/// <summary>
/// Minimal, Clarity.Analysis-private mirror of the match JSON fields the reconstructor actually
/// needs (champion/team identity per participant + a few match-level facts) — deliberately not
/// the Ingestion project's MatchDto (architectural isolation: Clarity.Analysis must never
/// reference Clarity.Ingestion).
/// </summary>
internal sealed class RawMatchDto
{
    public required RawMatchInfoDto Info { get; init; }
}

internal sealed class RawMatchInfoDto
{
    public required string GameVersion { get; init; }
    public required int QueueId { get; init; }
    public required IReadOnlyList<RawMatchParticipantDto> Participants { get; init; }
}

internal sealed class RawMatchParticipantDto
{
    public required int ParticipantId { get; init; }
    public required string Puuid { get; init; }
    public required int ChampionId { get; init; }
    public required string ChampionName { get; init; }
    public required int TeamId { get; init; }
    public required string TeamPosition { get; init; }
    public required int Summoner1Id { get; init; }
    public required int Summoner2Id { get; init; }
}
