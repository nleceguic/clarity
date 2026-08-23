using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IParticipantRepository
{
    Task<Participant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Participant>> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default);
    Task AddAsync(Participant participant, CancellationToken cancellationToken = default);
}

public sealed class ParticipantRepository(ClarityDbContext dbContext) : IParticipantRepository
{
    public Task<Participant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Participants.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<List<Participant>> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        dbContext.Participants.Where(p => p.MatchId == matchId).ToListAsync(cancellationToken);

    public async Task AddAsync(Participant participant, CancellationToken cancellationToken = default)
    {
        await dbContext.Participants.AddAsync(participant, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
