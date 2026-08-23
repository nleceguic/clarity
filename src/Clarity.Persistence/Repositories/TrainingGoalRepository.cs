using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface ITrainingGoalRepository
{
    Task<List<TrainingGoal>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task AddAsync(TrainingGoal goal, CancellationToken cancellationToken = default);
}

public sealed class TrainingGoalRepository(ClarityDbContext dbContext) : ITrainingGoalRepository
{
    public Task<List<TrainingGoal>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        dbContext.TrainingGoals.Where(g => g.PlayerId == playerId).ToListAsync(cancellationToken);

    public async Task AddAsync(TrainingGoal goal, CancellationToken cancellationToken = default)
    {
        await dbContext.TrainingGoals.AddAsync(goal, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
