using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IDuoProfileRepository
{
    Task<DuoProfile?> GetByPlayersAsync(Guid playerAId, Guid playerBId, CancellationToken cancellationToken = default);
    Task AddAsync(DuoProfile duoProfile, CancellationToken cancellationToken = default);
}

public sealed class DuoProfileRepository(ClarityDbContext dbContext) : IDuoProfileRepository
{
    public Task<DuoProfile?> GetByPlayersAsync(Guid playerAId, Guid playerBId, CancellationToken cancellationToken = default) =>
        dbContext.DuoProfiles.SingleOrDefaultAsync(
            d => d.PlayerAId == playerAId && d.PlayerBId == playerBId,
            cancellationToken);

    public async Task AddAsync(DuoProfile duoProfile, CancellationToken cancellationToken = default)
    {
        await dbContext.DuoProfiles.AddAsync(duoProfile, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
