using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPlayerRepository
{
    Task<Player?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Player?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task AddAsync(Player player, CancellationToken cancellationToken = default);

    /// <summary>Just the "en"/"es" preference — the one field a background job (Clarity.Worker) needs
    /// without loading the whole <see cref="Player"/> aggregate for every scheduled run.</summary>
    Task<string> GetPreferredLocaleAsync(Guid playerId, CancellationToken cancellationToken = default);

    Task SetPreferredLocaleAsync(Guid playerId, string locale, CancellationToken cancellationToken = default);
}

public sealed class PlayerRepository(ClarityDbContext dbContext) : IPlayerRepository
{
    public Task<Player?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Players.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<Player?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        dbContext.Players.SingleOrDefaultAsync(p => p.Email == email, cancellationToken);

    public async Task AddAsync(Player player, CancellationToken cancellationToken = default)
    {
        await dbContext.Players.AddAsync(player, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> GetPreferredLocaleAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        await dbContext.Players.Where(p => p.Id == playerId).Select(p => p.PreferredLocale).SingleOrDefaultAsync(cancellationToken) ?? "en";

    public async Task SetPreferredLocaleAsync(Guid playerId, string locale, CancellationToken cancellationToken = default)
    {
        var normalized = locale == "es" ? "es" : "en";
        await dbContext.Players
            .Where(p => p.Id == playerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.PreferredLocale, normalized), cancellationToken);
    }
}
