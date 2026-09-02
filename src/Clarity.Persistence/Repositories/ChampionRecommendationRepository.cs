using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IChampionRecommendationRepository
{
    Task<List<ChampionRecommendation>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default);
    Task AddAsync(ChampionRecommendation recommendation, CancellationToken cancellationToken = default);

    /// <summary>Clears every existing recommendation for a player profile before a fresh generation run — recommendations are fully regenerated each time, never patched in place.</summary>
    Task DeleteByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default);
}

public sealed class ChampionRecommendationRepository(ClarityDbContext dbContext) : IChampionRecommendationRepository
{
    public Task<List<ChampionRecommendation>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default) =>
        dbContext.ChampionRecommendations.Where(c => c.PlayerProfileId == playerProfileId).ToListAsync(cancellationToken);

    public async Task AddAsync(ChampionRecommendation recommendation, CancellationToken cancellationToken = default)
    {
        await dbContext.ChampionRecommendations.AddAsync(recommendation, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ChampionRecommendations.Where(c => c.PlayerProfileId == playerProfileId).ToListAsync(cancellationToken);
        if (existing.Count == 0)
        {
            return;
        }

        dbContext.ChampionRecommendations.RemoveRange(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
