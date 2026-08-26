using Clarity.Domain.Entities;

namespace Clarity.Ingestion.AccountLinking;

public interface IAccountLinkingService
{
    /// <summary>
    /// Resolves <paramref name="gameName"/>#<paramref name="tagLine"/> to a PUUID and persists a
    /// verified link to <paramref name="playerId"/>. Idempotent: re-linking an already-linked
    /// account to the SAME player refreshes cached summoner/rank data instead of duplicating the
    /// row. Throws <see cref="AccountAlreadyLinkedException"/> if the PUUID is linked to a
    /// different player, <see cref="AccountNotFoundException"/> if Riot has no such account,
    /// <see cref="RiotApiRateLimitedException"/> if Riot rate-limited any call in the chain.
    /// </summary>
    Task<Account> LinkAccountAsync(
        Guid playerId, string gameName, string tagLine, string region, CancellationToken cancellationToken = default);
}
