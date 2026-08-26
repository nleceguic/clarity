using Clarity.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IReconstructedTimelineRepository
{
    Task<ReconstructedTimeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default);
    Task UpsertAsync(ReconstructedTimeline reconstructedTimeline, CancellationToken cancellationToken = default);
}

public sealed class ReconstructedTimelineRepository(ClarityDbContext dbContext) : IReconstructedTimelineRepository
{
    public Task<ReconstructedTimeline?> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        dbContext.ReconstructedTimelines.SingleOrDefaultAsync(r => r.MatchId == matchId, cancellationToken);

    public async Task UpsertAsync(ReconstructedTimeline reconstructedTimeline, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ReconstructedTimelines
            .SingleOrDefaultAsync(r => r.MatchId == reconstructedTimeline.MatchId, cancellationToken);

        if (existing is null)
        {
            await dbContext.ReconstructedTimelines.AddAsync(reconstructedTimeline, cancellationToken);
        }
        else
        {
            dbContext.ReconstructedTimelines.Entry(existing).CurrentValues.SetValues(reconstructedTimeline);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
