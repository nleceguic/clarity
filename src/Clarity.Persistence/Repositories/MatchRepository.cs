using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IMatchRepository
{
    Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default);
    Task AddAsync(Match match, CancellationToken cancellationToken = default);
}

public sealed class MatchRepository(ClarityDbContext dbContext) : IMatchRepository
{
    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.RiotMatchId == riotMatchId, cancellationToken);

    public async Task AddAsync(Match match, CancellationToken cancellationToken = default)
    {
        await dbContext.Matches.AddAsync(match, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
