using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IChampionRecommendationRepository
{
    Task<List<ChampionRecommendation>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default);
    Task AddAsync(ChampionRecommendation recommendation, CancellationToken cancellationToken = default);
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
}
