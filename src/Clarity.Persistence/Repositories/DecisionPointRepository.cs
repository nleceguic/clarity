using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IDecisionPointRepository
{
    Task<DecisionPoint?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<DecisionPoint>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default);
    Task AddAsync(DecisionPoint decisionPoint, CancellationToken cancellationToken = default);
}

public sealed class DecisionPointRepository(ClarityDbContext dbContext) : IDecisionPointRepository
{
    public Task<DecisionPoint?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.DecisionPoints.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<List<DecisionPoint>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default) =>
        dbContext.DecisionPoints
            .Where(d => d.ParticipantId == participantId)
            .OrderBy(d => d.TimestampMs)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(DecisionPoint decisionPoint, CancellationToken cancellationToken = default)
    {
        await dbContext.DecisionPoints.AddAsync(decisionPoint, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
