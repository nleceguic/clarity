using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IRootCauseRepository
{
    Task<RootCause?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default);
    Task AddAsync(RootCause rootCause, CancellationToken cancellationToken = default);

    /// <summary>Inserts a new root cause for <see cref="RootCause.PatternId"/>, or replaces the existing row — <see cref="RootCause"/> is recomputed fresh on every pattern recomputation, not append-only (the unique index on PatternId means only one can ever exist).</summary>
    Task UpsertAsync(RootCause rootCause, CancellationToken cancellationToken = default);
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

    public async Task UpsertAsync(RootCause rootCause, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.RootCauses.SingleOrDefaultAsync(r => r.PatternId == rootCause.PatternId, cancellationToken);
        if (existing is not null)
        {
            dbContext.RootCauses.Remove(existing);
        }

        await dbContext.RootCauses.AddAsync(rootCause, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
