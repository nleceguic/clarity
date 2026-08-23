using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPlayerProfileRepository
{
    Task<PlayerProfile?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task AddAsync(PlayerProfile profile, CancellationToken cancellationToken = default);
}

public sealed class PlayerProfileRepository(ClarityDbContext dbContext) : IPlayerProfileRepository
{
    public Task<PlayerProfile?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        dbContext.PlayerProfiles.SingleOrDefaultAsync(p => p.PlayerId == playerId, cancellationToken);

    public async Task AddAsync(PlayerProfile profile, CancellationToken cancellationToken = default)
    {
        await dbContext.PlayerProfiles.AddAsync(profile, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
