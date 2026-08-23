using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface ITimelineRepository
{
    Task<Timeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default);
    Task AddAsync(Timeline timeline, CancellationToken cancellationToken = default);
}

public sealed class TimelineRepository(ClarityDbContext dbContext) : ITimelineRepository
{
    public Task<Timeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        dbContext.Timelines.SingleOrDefaultAsync(t => t.MatchId == matchId, cancellationToken);

    public async Task AddAsync(Timeline timeline, CancellationToken cancellationToken = default)
    {
        await dbContext.Timelines.AddAsync(timeline, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
