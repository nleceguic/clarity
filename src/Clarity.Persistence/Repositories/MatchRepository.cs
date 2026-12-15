using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

/// <summary>
/// One match a player participated in, with just enough participant context (Phase 14's Matches API
/// list view) to avoid a second round trip per match — a query projection, not a domain concept, so
/// it lives here rather than in <c>Clarity.Domain</c> (same reasoning as <see cref="PlayerErrorRecord"/>).
/// </summary>
public sealed record PlayerMatchRecord(
    Match Match, Guid ParticipantId, int ChampionId, string ChampionName, Role Role, bool Win);

/// <summary>A stored match that still needs analysis for at least one participant.</summary>
public sealed record PendingAnalysisMatch(Guid MatchId, string RiotMatchId);

public interface IMatchRepository
{
    Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default);
    Task<HashSet<string>> GetExistingRiotMatchIdsAsync(IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Matches with raw JSON in which at least one participant has not been analyzed with
    /// <paramref name="versions"/>, oldest first: newly ingested matches, matches a second linked account
    /// was just linked to, matches whose analysis failed earlier, and every analyzed match after an
    /// engine version change.
    /// </summary>
    Task<List<Guid>> GetIdsWithUnanalyzedParticipantsAsync(AnalysisEngineVersions versions, CancellationToken cancellationToken = default);

    /// <summary>
    /// The same pending-analysis condition as <see cref="GetIdsWithUnanalyzedParticipantsAsync"/>, restricted
    /// to participants of the given accounts, oldest first.
    /// </summary>
    Task<List<PendingAnalysisMatch>> GetPendingAnalysisForAccountsAsync(
        IReadOnlyCollection<Guid> accountIds, AnalysisEngineVersions versions, CancellationToken cancellationToken = default);

    /// <summary>The match's stored raw Match-V5 JSON, or null if the match doesn't exist or has none.</summary>
    Task<string?> GetRawMatchJsonAsync(Guid matchId, CancellationToken cancellationToken = default);

    /// <summary>Every match one of a player's linked accounts participated in, newest first — the source data for GET /api/v1/matches (Phase 14).</summary>
    Task<List<PlayerMatchRecord>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The only way raw_match_json/raw_timeline_json are ever written — both are set exactly
    /// once, at insert time. There is deliberately no Update method for them (Spec §10.3: raw
    /// ingested facts are immutable once stored).
    /// </summary>
    Task AddAsync(Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default);
}

public sealed class MatchRepository(ClarityDbContext dbContext) : IMatchRepository
{
    public Task<Match?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Match?> GetByRiotMatchIdAsync(string riotMatchId, CancellationToken cancellationToken = default) =>
        dbContext.Matches.SingleOrDefaultAsync(m => m.RiotMatchId == riotMatchId, cancellationToken);

    public async Task<HashSet<string>> GetExistingRiotMatchIdsAsync(
        IEnumerable<string> riotMatchIds, CancellationToken cancellationToken = default)
    {
        var candidates = riotMatchIds.ToList();
        var existing = await dbContext.Matches
            .Where(m => candidates.Contains(m.RiotMatchId))
            .Select(m => m.RiotMatchId)
            .ToListAsync(cancellationToken);
        return [.. existing];
    }

    public Task<List<Guid>> GetIdsWithUnanalyzedParticipantsAsync(AnalysisEngineVersions versions, CancellationToken cancellationToken = default) =>
        dbContext.Matches
            .Where(m => EF.Property<string?>(m, "RawMatchJson") != null && EF.Property<string?>(m, "RawTimelineJson") != null)
            .Where(m => dbContext.Participants.Any(p =>
                p.MatchId == m.Id &&
                !dbContext.ParticipantAnalyses.Any(a =>
                    a.ParticipantId == p.Id &&
                    a.DecisionEngineVersion == versions.Decisions &&
                    a.KnowledgeEngineVersion == versions.Knowledge)))
            .OrderBy(m => m.GameStartUtc)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

    public Task<List<PendingAnalysisMatch>> GetPendingAnalysisForAccountsAsync(
        IReadOnlyCollection<Guid> accountIds, AnalysisEngineVersions versions, CancellationToken cancellationToken = default) =>
        dbContext.Matches
            .Where(m => EF.Property<string?>(m, "RawMatchJson") != null && EF.Property<string?>(m, "RawTimelineJson") != null)
            .Where(m => dbContext.Participants.Any(p =>
                p.MatchId == m.Id &&
                accountIds.Contains(p.AccountId) &&
                !dbContext.ParticipantAnalyses.Any(a =>
                    a.ParticipantId == p.Id &&
                    a.DecisionEngineVersion == versions.Decisions &&
                    a.KnowledgeEngineVersion == versions.Knowledge)))
            .OrderBy(m => m.GameStartUtc)
            .Select(m => new PendingAnalysisMatch(m.Id, m.RiotMatchId))
            .ToListAsync(cancellationToken);

    public Task<string?> GetRawMatchJsonAsync(Guid matchId, CancellationToken cancellationToken = default) =>
        dbContext.Matches
            .Where(m => m.Id == matchId)
            .Select(m => EF.Property<string?>(m, "RawMatchJson"))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task AddAsync(
        Match match, string rawMatchJson, string rawTimelineJson, CancellationToken cancellationToken = default)
    {
        await dbContext.Matches.AddAsync(match, cancellationToken);
        dbContext.Entry(match).Property("RawMatchJson").CurrentValue = rawMatchJson;
        dbContext.Entry(match).Property("RawTimelineJson").CurrentValue = rawTimelineJson;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<List<PlayerMatchRecord>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        (from account in dbContext.Accounts
         where account.PlayerId == playerId
         join participant in dbContext.Participants on account.Id equals participant.AccountId
         join match in dbContext.Matches on participant.MatchId equals match.Id
         orderby match.GameStartUtc descending
         select new PlayerMatchRecord(match, participant.Id, participant.ChampionId, participant.ChampionName, participant.Role, participant.Win))
        .ToListAsync(cancellationToken);
}
