using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPlayerKnowledgeStateRepository
{
    Task<List<PlayerKnowledgeState>> GetByParticipantAsync(Guid participantId, CancellationToken cancellationToken = default);
    Task AddAsync(PlayerKnowledgeState state, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IReadOnlyCollection<PlayerKnowledgeState> states, CancellationToken cancellationToken = default);
}

public sealed class PlayerKnowledgeStateRepository(ClarityDbContext dbContext) : IPlayerKnowledgeStateRepository
{
    public Task<List<PlayerKnowledgeState>> GetByParticipantAsync(Guid participantId, CancellationToken cancellationToken = default) =>
        dbContext.PlayerKnowledgeStates
            .Where(s => s.ParticipantId == participantId)
            .OrderBy(s => s.TimestampMs)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(PlayerKnowledgeState state, CancellationToken cancellationToken = default)
    {
        await dbContext.PlayerKnowledgeStates.AddAsync(state, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<PlayerKnowledgeState> states, CancellationToken cancellationToken = default)
    {
        if (states.Count == 0)
        {
            return;
        }

        await dbContext.PlayerKnowledgeStates.AddRangeAsync(states, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
