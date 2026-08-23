using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPatternRepository
{
    Task<Pattern?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Pattern>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default);
    Task AddAsync(Pattern pattern, CancellationToken cancellationToken = default);
}

public sealed class PatternRepository(ClarityDbContext dbContext) : IPatternRepository
{
    public Task<Pattern?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Patterns.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<List<Pattern>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default) =>
        dbContext.Patterns.Where(p => p.PlayerProfileId == playerProfileId).ToListAsync(cancellationToken);

    public async Task AddAsync(Pattern pattern, CancellationToken cancellationToken = default)
    {
        await dbContext.Patterns.AddAsync(pattern, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
