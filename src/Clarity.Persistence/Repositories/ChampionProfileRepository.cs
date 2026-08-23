using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IChampionProfileRepository
{
    Task<ChampionProfile?> GetByChampionAndPatchAsync(int championId, string patchVersion, CancellationToken cancellationToken = default);
    Task AddAsync(ChampionProfile profile, CancellationToken cancellationToken = default);
}

public sealed class ChampionProfileRepository(ClarityDbContext dbContext) : IChampionProfileRepository
{
    public Task<ChampionProfile?> GetByChampionAndPatchAsync(int championId, string patchVersion, CancellationToken cancellationToken = default) =>
        dbContext.ChampionProfiles.SingleOrDefaultAsync(
            c => c.ChampionId == championId && c.PatchVersion == patchVersion,
            cancellationToken);

    public async Task AddAsync(ChampionProfile profile, CancellationToken cancellationToken = default)
    {
        await dbContext.ChampionProfiles.AddAsync(profile, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
