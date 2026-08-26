using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IAiCoachInteractionRepository
{
    Task<List<AiCoachInteraction>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task AddAsync(AiCoachInteraction interaction, CancellationToken cancellationToken = default);
}

public sealed class AiCoachInteractionRepository(ClarityDbContext dbContext) : IAiCoachInteractionRepository
{
    public Task<List<AiCoachInteraction>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        dbContext.AiCoachInteractions
            .Where(i => i.PlayerId == playerId)
            .OrderByDescending(i => i.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(AiCoachInteraction interaction, CancellationToken cancellationToken = default)
    {
        await dbContext.AiCoachInteractions.AddAsync(interaction, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
