namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Riot models two independent routing schemes (Spec §8.1): continental routing
/// (europe/americas/asia) for Account-V1 and Match-V5, and platform routing (e.g. euw1, na1)
/// for Summoner-V4 and League-V4. Both are configuration, never hardcoded — a Clarity deployment
/// serving a different platform region only changes these two values.
/// </summary>
public sealed class RiotApiOptions
{
    public required string ApiKey { get; set; }

    public required string PlatformRegion { get; set; }

    public required string ContinentalRegion { get; set; }
}
