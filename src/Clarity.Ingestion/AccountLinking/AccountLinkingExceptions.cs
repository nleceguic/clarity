namespace Clarity.Ingestion.AccountLinking;

/// <summary>Base type for every domain-level failure <see cref="IAccountLinkingService"/> can raise.</summary>
public abstract class AccountLinkingException(string message) : Exception(message);

/// <summary>Riot has no account for the given Riot ID (Account-V1 returned 404).</summary>
public sealed class AccountNotFoundException(string gameName, string tagLine)
    : AccountLinkingException($"No Riot account found for '{gameName}#{tagLine}'.")
{
    public string GameName { get; } = gameName;
    public string TagLine { get; } = tagLine;
}

/// <summary>
/// The resolved PUUID is already linked to a different Clarity player. Ownership is exclusive —
/// one Riot account maps to exactly one Clarity player (REQ-DATA-001), enforced here and by the
/// unique index on accounts.puuid at the database level.
/// </summary>
public sealed class AccountAlreadyLinkedException(string puuid, Guid linkedToPlayerId)
    : AccountLinkingException($"Riot account '{puuid}' is already linked to a different player.")
{
    public string Puuid { get; } = puuid;
    public Guid LinkedToPlayerId { get; } = linkedToPlayerId;
}

/// <summary>Riot rate-limited one of the calls needed to complete the link. Carries Riot's Retry-After hint, if any, through to the HTTP layer.</summary>
public sealed class RiotApiRateLimitedException(TimeSpan? retryAfter)
    : AccountLinkingException("The Riot API is rate-limited; try again later.")
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>Riot returned a response Clarity could not parse. Distinct from rate-limited/not-found so callers can tell a Riot-side schema surprise apart from an expected outcome.</summary>
public sealed class RiotApiUnexpectedResponseException(string message) : AccountLinkingException(message);

/// <summary>
/// Clarity supports EUW only at MVP (deliberate scope decision, 2026-08-25 — not a technical
/// limitation of <see cref="IAccountLinkingService"/> itself). Rejected before any Riot API call
/// is made.
/// </summary>
public sealed class UnsupportedRegionException(string region)
    : AccountLinkingException($"Region '{region}' is not supported. Only EUW (euw1) is supported at this time.")
{
    public string Region { get; } = region;
}
