using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IAccountRepository
{
    Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default);
    Task<Account?> GetByPlayerAndRegionAsync(Guid playerId, string region, CancellationToken cancellationToken = default);

    /// <summary>Every account linked to a player — used by the API layer's ownership-scoping checks (Phase 14), which cannot assume a player has only one linked account even though MVP only supports one region.</summary>
    Task<List<Account>> GetAllByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task AddAsync(Account account, CancellationToken cancellationToken = default);
    Task UpdateAsync(Account account, CancellationToken cancellationToken = default);
}

public sealed class AccountRepository(ClarityDbContext dbContext) : IAccountRepository
{
    public Task<Account?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task<Account?> GetByPuuidAsync(string puuid, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.Puuid == puuid, cancellationToken);

    public Task<Account?> GetByPlayerAndRegionAsync(Guid playerId, string region, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.SingleOrDefaultAsync(a => a.PlayerId == playerId && a.Region == region, cancellationToken);

    public Task<List<Account>> GetAllByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        dbContext.Accounts.Where(a => a.PlayerId == playerId).ToListAsync(cancellationToken);

    public async Task AddAsync(Account account, CancellationToken cancellationToken = default)
    {
        await dbContext.Accounts.AddAsync(account, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Account account, CancellationToken cancellationToken = default)
    {
        dbContext.Accounts.Update(account);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
