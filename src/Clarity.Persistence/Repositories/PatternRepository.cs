using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

/// <summary>
/// One <see cref="Error"/> row plus the match context <see cref="Analysis.Patterns.IPatternEngine"/>
/// needs to group by match and order chronologically — a query projection, not a domain concept, so it
/// lives here rather than in <c>Clarity.Domain</c>. Deliberately NOT a Clarity.Analysis model: per the
/// module dependency rules, Clarity.Persistence stays decoupled from Clarity.Analysis; the mapping
/// into <c>Clarity.Analysis.Patterns.Models.MatchErrorSample</c> happens in Clarity.Worker, the same
/// composition-layer split every prior phase has used.
/// </summary>
public sealed record PlayerErrorRecord(Guid MatchId, DateTimeOffset GameStartUtc, ErrorTaxonomyCode TaxonomyCode, string Severity, Confidence Confidence);

/// <summary>Strength-side mirror of <see cref="PlayerErrorRecord"/>.</summary>
public sealed record PlayerStrengthRecord(Guid MatchId, DateTimeOffset GameStartUtc, string Category, Confidence Confidence);

public interface IPatternRepository
{
    Task<Pattern?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Pattern>> GetByPlayerProfileIdAsync(Guid playerProfileId, CancellationToken cancellationToken = default);
    Task AddAsync(Pattern pattern, CancellationToken cancellationToken = default);

    /// <summary>Inserts a new pattern for (PlayerProfileId, TaxonomyCode), or updates the existing row in place — Pattern is a mutable, incrementally-recomputed aggregate (Spec §16/§26), not an append-only record.</summary>
    Task UpsertAsync(Pattern pattern, CancellationToken cancellationToken = default);

    /// <summary>Every Error record across every match any of this player's linked accounts participated in, with enough match context (id, start time) for <see cref="Analysis.Patterns.IPatternEngine"/>'s per-match grouping and chronological ordering.</summary>
    Task<List<PlayerErrorRecord>> GetErrorRecordsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>Strength-side mirror of <see cref="GetErrorRecordsForPlayerAsync"/>.</summary>
    Task<List<PlayerStrengthRecord>> GetStrengthRecordsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>The player's <see cref="PlayerProfile"/> id, if one exists — Pattern rows FK to it, and (like every other cross-match aggregate in this codebase) nothing populates PlayerProfile automatically yet, so callers gate on this returning non-null.</summary>
    Task<Guid?> GetPlayerProfileIdAsync(Guid playerId, CancellationToken cancellationToken = default);

    /// <summary>Every distinct player id that has at least one <see cref="PlayerProfile"/> row — the population <see cref="GetPlayerProfileIdAsync"/>'s gate lets through.</summary>
    Task<List<Guid>> GetPlayerIdsWithProfileAsync(CancellationToken cancellationToken = default);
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

    public async Task UpsertAsync(Pattern pattern, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.Patterns.SingleOrDefaultAsync(
            p => p.PlayerProfileId == pattern.PlayerProfileId && p.TaxonomyCode == pattern.TaxonomyCode, cancellationToken);

        if (existing is null)
        {
            await dbContext.Patterns.AddAsync(pattern, cancellationToken);
        }
        else
        {
            existing.Occurrences = pattern.Occurrences;
            existing.GamesAffected = pattern.GamesAffected;
            existing.GamesSampled = pattern.GamesSampled;
            existing.Trend = pattern.Trend;
            existing.Impact = pattern.Impact;
            existing.Confidence = pattern.Confidence;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Errors from each participant's most recent decision engine version only: older versions stay stored but are superseded.</summary>
    public async Task<List<PlayerErrorRecord>> GetErrorRecordsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var rows = await (from account in dbContext.Accounts
                          where account.PlayerId == playerId
                          join participant in dbContext.Participants on account.Id equals participant.AccountId
                          join match in dbContext.Matches on participant.MatchId equals match.Id
                          join decisionPoint in dbContext.DecisionPoints on participant.Id equals decisionPoint.ParticipantId
                          join error in dbContext.Set<Error>() on decisionPoint.Id equals error.DecisionPointId
                          select new
                          {
                              participant.Id,
                              decisionPoint.EngineVersion,
                              Record = new PlayerErrorRecord(match.Id, match.GameStartUtc, error.TaxonomyCode, error.Severity, error.Confidence),
                          })
            .ToListAsync(cancellationToken);

        var latest = await LatestDecisionVersionsAsync(rows.Select(r => r.Id), cancellationToken);
        return rows.Where(r => r.EngineVersion == latest[r.Id]).Select(r => r.Record).ToList();
    }

    /// <summary>Strength-side mirror of <see cref="GetErrorRecordsForPlayerAsync"/>.</summary>
    public async Task<List<PlayerStrengthRecord>> GetStrengthRecordsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var rows = await (from account in dbContext.Accounts
                          where account.PlayerId == playerId
                          join participant in dbContext.Participants on account.Id equals participant.AccountId
                          join match in dbContext.Matches on participant.MatchId equals match.Id
                          join decisionPoint in dbContext.DecisionPoints on participant.Id equals decisionPoint.ParticipantId
                          join strength in dbContext.Set<Strength>() on decisionPoint.Id equals strength.DecisionPointId
                          select new
                          {
                              participant.Id,
                              decisionPoint.EngineVersion,
                              Record = new PlayerStrengthRecord(match.Id, match.GameStartUtc, strength.Category, strength.Confidence),
                          })
            .ToListAsync(cancellationToken);

        var latest = await LatestDecisionVersionsAsync(rows.Select(r => r.Id), cancellationToken);
        return rows.Where(r => r.EngineVersion == latest[r.Id]).Select(r => r.Record).ToList();
    }

    /// <summary>
    /// The most recent decision engine version per participant, over all of its decision points: a newer
    /// version that found no error (or no strength) still supersedes an older one that did.
    /// </summary>
    private async Task<Dictionary<Guid, EngineVersion>> LatestDecisionVersionsAsync(IEnumerable<Guid> participantIds, CancellationToken cancellationToken)
    {
        var ids = participantIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var versions = await dbContext.DecisionPoints
            .Where(d => ids.Contains(d.ParticipantId))
            .Select(d => new { d.ParticipantId, d.EngineVersion })
            .Distinct()
            .ToListAsync(cancellationToken);
        return versions.GroupBy(v => v.ParticipantId).ToDictionary(g => g.Key, g => g.Max(v => v.EngineVersion));
    }

    public Task<Guid?> GetPlayerProfileIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        dbContext.PlayerProfiles.Where(p => p.PlayerId == playerId).Select(p => (Guid?)p.Id).SingleOrDefaultAsync(cancellationToken);

    public Task<List<Guid>> GetPlayerIdsWithProfileAsync(CancellationToken cancellationToken = default) =>
        dbContext.PlayerProfiles.Select(p => p.PlayerId).ToListAsync(cancellationToken);
}
