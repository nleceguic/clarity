using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IParticipantRepository
{
    Task<Participant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Participant>> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default);
    Task AddAsync(Participant participant, CancellationToken cancellationToken = default);

    /// <summary>Records that the participant was analyzed with <paramref name="versions"/>. A second call for the same versions is a no-op.</summary>
    Task MarkAnalyzedAsync(Guid participantId, AnalysisEngineVersions versions, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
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

    public async Task MarkAnalyzedAsync(Guid participantId, AnalysisEngineVersions versions, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var exists = await dbContext.ParticipantAnalyses.AnyAsync(
            a => a.ParticipantId == participantId &&
                 a.DecisionEngineVersion == versions.Decisions &&
                 a.KnowledgeEngineVersion == versions.Knowledge,
            cancellationToken);
        if (exists)
        {
            return;
        }

        await dbContext.ParticipantAnalyses.AddAsync(new ParticipantAnalysis
        {
            ParticipantId = participantId,
            DecisionEngineVersion = versions.Decisions,
            KnowledgeEngineVersion = versions.Knowledge,
            AnalyzedAtUtc = nowUtc,
        }, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
