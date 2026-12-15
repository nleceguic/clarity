using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.Ingestion.Tests.MatchIngestion;

internal sealed class FakeMatchRepository : IMatchRepository
{
    public List<(Match Match, string RawMatchJson, string RawTimelineJson)> AddedMatches { get; } = [];

    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedMatches.Select(a => a.Match).SingleOrDefault(m => m.Id == id));

    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedMatches.Select(a => a.Match).SingleOrDefault(m => m.RiotMatchId == riotMatchId));

    public Task<HashSet<string>> GetExistingRiotMatchIdsAsync(
        IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default)
    {
        var existingIds = AddedMatches.Select(a => a.Match.RiotMatchId).ToHashSet();
        return Task.FromResult(riotMatchIds.Where(existingIds.Contains).ToHashSet());
    }

    public Task<List<Guid>> GetIdsWithUnanalyzedParticipantsAsync(AnalysisEngineVersions versions, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<Guid>());

    public Task<List<PendingAnalysisMatch>> GetPendingAnalysisForAccountsAsync(
        IReadOnlyCollection<Guid> accountIds, AnalysisEngineVersions versions, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<PendingAnalysisMatch>());

    public Task<string?> GetRawMatchJsonAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AddedMatches.Where(a => a.Match.Id == matchId).Select(a => (string?)a.RawMatchJson).SingleOrDefault());

    public Task AddAsync(
        Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default)
    {
        AddedMatches.Add((match, rawMatchJson, rawTimelineJson));
        return Task.CompletedTask;
    }

    public Task<List<PlayerMatchRecord>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new List<PlayerMatchRecord>());
}
