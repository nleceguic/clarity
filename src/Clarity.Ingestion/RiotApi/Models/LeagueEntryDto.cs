namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>League-V4 entries by-puuid response (Spec §8.1) — one entry per ranked queue.</summary>
public sealed record LeagueEntryDto
{
    /// <summary>Not marked required by Riot's own API reference — kept nullable.</summary>
    public string? LeagueId { get; init; }

    public required string Puuid { get; init; }

    /// <summary>Legacy field, explicitly documented as deprecated in favor of <see cref="Puuid"/>.</summary>
    public string? SummonerId { get; init; }

    public required string QueueType { get; init; }

    /// <summary>Not marked required by Riot's own API reference — kept nullable.</summary>
    public string? Tier { get; init; }

    /// <summary>Division within the tier: "I", "II", "III", or "IV". Not marked required by Riot's own API reference — kept nullable.</summary>
    public string? Rank { get; init; }

    public required int LeaguePoints { get; init; }

    public required int Wins { get; init; }

    public required int Losses { get; init; }

    public required bool HotStreak { get; init; }

    public required bool Veteran { get; init; }

    public required bool FreshBlood { get; init; }

    public required bool Inactive { get; init; }

    public MiniSeriesDto? MiniSeries { get; init; }
}

public sealed record MiniSeriesDto
{
    public required int Losses { get; init; }

    /// <summary>Per-game result string, e.g. "WNNN" (Win/Not-yet-played/Not-yet-played/Not-yet-played).</summary>
    public required string Progress { get; init; }

    public required int Target { get; init; }

    public required int Wins { get; init; }
}
