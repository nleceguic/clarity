using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

/// <summary>A decision point timestamp with no knowledge row for its participant, plus what is needed to recompute it.</summary>
public sealed record DecisionKnowledgeGap(Guid ParticipantId, Guid MatchId, string Puuid, int TimestampMs);

public interface IPlayerKnowledgeStateRepository
{
    Task<List<PlayerKnowledgeState>> GetByParticipantAsync(Guid participantId, CancellationToken cancellationToken = default);
    Task<bool> AnyForParticipantAsync(Guid participantId, CancellationToken cancellationToken = default);

    /// <summary>Rows for one participant at exactly the given timestamps (e.g. its decision points'), served by <c>ix_pks_participant_time</c>.</summary>
    Task<List<PlayerKnowledgeState>> GetByParticipantAtTimestampsAsync(
        Guid participantId, IReadOnlyCollection<int> timestampsMs, CancellationToken cancellationToken = default);
    /// <summary>Decision point timestamps that have no knowledge row for their participant (e.g. matches analyzed before decision timestamps were persisted).</summary>
    Task<List<DecisionKnowledgeGap>> GetDecisionTimestampsWithoutKnowledgeAsync(CancellationToken cancellationToken = default);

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

    public Task<bool> AnyForParticipantAsync(Guid participantId, CancellationToken cancellationToken = default) =>
        dbContext.PlayerKnowledgeStates.AnyAsync(s => s.ParticipantId == participantId, cancellationToken);

    public async Task<List<PlayerKnowledgeState>> GetByParticipantAtTimestampsAsync(
        Guid participantId, IReadOnlyCollection<int> timestampsMs, CancellationToken cancellationToken = default)
    {
        if (timestampsMs.Count == 0)
        {
            return [];
        }

        var timestamps = timestampsMs.Distinct().ToList();
        return await dbContext.PlayerKnowledgeStates
            .Where(s => s.ParticipantId == participantId && timestamps.Contains(s.TimestampMs))
            .OrderBy(s => s.TimestampMs)
            .ToListAsync(cancellationToken);
    }

    public Task<List<DecisionKnowledgeGap>> GetDecisionTimestampsWithoutKnowledgeAsync(CancellationToken cancellationToken = default) =>
        (from decisionPoint in dbContext.DecisionPoints
         where !dbContext.PlayerKnowledgeStates.Any(
             k => k.ParticipantId == decisionPoint.ParticipantId && k.TimestampMs == decisionPoint.TimestampMs)
         join participant in dbContext.Participants on decisionPoint.ParticipantId equals participant.Id
         select new DecisionKnowledgeGap(participant.Id, participant.MatchId, participant.Puuid, decisionPoint.TimestampMs))
        .Distinct()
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
