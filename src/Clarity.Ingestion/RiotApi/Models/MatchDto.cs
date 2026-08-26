namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Match-V5 match-by-id response (Spec §8.1) — full post-game data for all 10 participants.</summary>
public sealed record MatchDto
{
    public required MatchMetadataDto Metadata { get; init; }

    public required MatchInfoDto Info { get; init; }
}

public sealed record MatchMetadataDto
{
    public required string DataVersion { get; init; }

    public required string MatchId { get; init; }

    public required IReadOnlyList<string> Participants { get; init; }
}

public sealed record MatchInfoDto
{
    public string? EndOfGameResult { get; init; }

    public required long GameCreation { get; init; }

    public required long GameDuration { get; init; }

    public long? GameEndTimestamp { get; init; }

    public required long GameId { get; init; }

    public required string GameMode { get; init; }

    public required string GameName { get; init; }

    public required long GameStartTimestamp { get; init; }

    public required string GameType { get; init; }

    public required string GameVersion { get; init; }

    public required int MapId { get; init; }

    public required string PlatformId { get; init; }

    public required int QueueId { get; init; }

    public string? TournamentCode { get; init; }

    public required IReadOnlyList<ParticipantDto> Participants { get; init; }

    public required IReadOnlyList<TeamDto> Teams { get; init; }
}
