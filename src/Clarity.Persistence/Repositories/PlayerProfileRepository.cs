using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPlayerProfileRepository
{
    Task<PlayerProfile?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task AddAsync(PlayerProfile profile, CancellationToken cancellationToken = default);

    /// <summary>Updates the existing row for <see cref="PlayerProfile.PlayerId"/> in place, or inserts a new one if none exists yet.</summary>
    Task UpsertAsync(PlayerProfile profile, CancellationToken cancellationToken = default);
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

    public async Task UpsertAsync(PlayerProfile profile, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.PlayerProfiles.SingleOrDefaultAsync(p => p.PlayerId == profile.PlayerId, cancellationToken);
        if (existing is null)
        {
            await dbContext.PlayerProfiles.AddAsync(profile, cancellationToken);
        }
        else
        {
            existing.WinRate = profile.WinRate;
            existing.AverageKda = profile.AverageKda;
            existing.AverageCsPerMinute = profile.AverageCsPerMinute;
            existing.AverageGoldPerMinute = profile.AverageGoldPerMinute;
            existing.AverageXpPerMinute = profile.AverageXpPerMinute;
            existing.AggressionScore = profile.AggressionScore;
            existing.RiskTolerance = profile.RiskTolerance;
            existing.LastUpdatedAtUtc = profile.LastUpdatedAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
