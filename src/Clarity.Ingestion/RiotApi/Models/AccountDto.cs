namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>Account-V1 by-riot-id response (Spec §8.1) — resolves a Riot ID to a durable PUUID.</summary>
public sealed record AccountDto
{
    public required string Puuid { get; init; }

    /// <summary>Per Riot's API reference: "may be excluded from the response if the account doesn't have a gameName".</summary>
    public string? GameName { get; init; }

    /// <summary>Per Riot's API reference: "may be excluded from the response if the account doesn't have a tagLine".</summary>
    public string? TagLine { get; init; }
}
