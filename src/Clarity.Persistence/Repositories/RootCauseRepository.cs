using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IRootCauseRepository
{
    Task<RootCause?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default);
    Task AddAsync(RootCause rootCause, CancellationToken cancellationToken = default);
}

public sealed class RootCauseRepository(ClarityDbContext dbContext) : IRootCauseRepository
{
    public Task<RootCause?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default) =>
        dbContext.RootCauses.SingleOrDefaultAsync(r => r.PatternId == patternId, cancellationToken);

    public async Task AddAsync(RootCause rootCause, CancellationToken cancellationToken = default)
    {
        await dbContext.RootCauses.AddAsync(rootCause, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
