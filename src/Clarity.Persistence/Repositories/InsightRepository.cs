using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IInsightRepository
{
    Task<Insight?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Insight>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default);
    Task AddAsync(Insight insight, CancellationToken cancellationToken = default);
}

public sealed class InsightRepository(ClarityDbContext dbContext) : IInsightRepository
{
    public Task<Insight?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Insights.SingleOrDefaultAsync(i => i.Id == id, cancellationToken);

    public Task<List<Insight>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default) =>
        dbContext.Insights.Where(i => i.ParticipantId == participantId).ToListAsync(cancellationToken);

    public async Task AddAsync(Insight insight, CancellationToken cancellationToken = default)
    {
        await dbContext.Insights.AddAsync(insight, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
