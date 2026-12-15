using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.Tests.MatchIngestion;

internal sealed class FakeParticipantRepository : IParticipantRepository
{
    public List<Participant> AddedParticipants { get; } = [];

    public Task<Participant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedParticipants.SingleOrDefault(p => p.Id == id));

    public Task<List<Participant>> GetByMatchIdAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedParticipants.Where(p => p.MatchId == matchId).ToList());

    public Task AddAsync(Participant participant, CancellationToken cancellationToken = default)
    {
        AddedParticipants.Add(participant);
        return Task.CompletedTask;
    }

    public Task MarkAnalyzedAsync(Guid participantId, AnalysisEngineVersions versions, DateTimeOffset nowUtc, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
