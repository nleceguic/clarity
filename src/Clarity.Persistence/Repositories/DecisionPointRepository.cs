using Clarity.Domain.Entities;
using Clarity.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

/// <summary>One decision point plus its full Spec §14/§15/§16 aggregate — the read-side mirror of <see cref="IDecisionPointRepository.AddAggregateAsync"/>, for the Phase 14 Matches API's decisions endpoint.</summary>
public sealed record DecisionPointAggregate(
    DecisionPoint DecisionPoint, Decision? Decision, IReadOnlyList<Alternative> Alternatives,
    IReadOnlyList<Error> Errors, IReadOnlyList<Strength> Strengths);

/// <summary>One participant's decision count per quality level, from its most recent engine version, with the mean quality confidence (null without decisions).</summary>
public sealed record DecisionQualitySummary(
    int DecisionCount, IReadOnlyDictionary<DecisionQualityLevel, int> CountByLevel, decimal? MeanConfidence);

/// <summary>
/// Every engine version's decision points stay stored (Spec §11); the participant-scoped reads return
/// only the most recent version the participant has rows for.
/// </summary>
public interface IDecisionPointRepository
{
    Task<DecisionPoint?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The participant's decision points from its most recent engine version.</summary>
    Task<List<DecisionPoint>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default);

    Task<bool> AnyForParticipantAsync(Guid participantId, EngineVersion engineVersion, CancellationToken cancellationToken = default);
    Task AddAsync(DecisionPoint decisionPoint, CancellationToken cancellationToken = default);

    /// <summary>The participant's decision points from its most recent engine version, each with its full aggregate — batched (not N+1) via one query per child type, then zipped in memory.</summary>
    Task<List<DecisionPointAggregate>> GetAggregatesByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decision quality per participant, counting the same decision points as <see cref="GetByParticipantIdAsync"/>.
    /// An analyzed participant without decision points gets a zero count; one that was never analyzed is absent.
    /// </summary>
    Task<Dictionary<Guid, DecisionQualitySummary>> GetQualitySummariesAsync(
        IReadOnlyCollection<Guid> participantIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a full Spec §11 decision-point aggregate in one save — the <see cref="DecisionPoint"/>
    /// row plus its 1—1 <see cref="Decision"/>, 1—N <see cref="Alternative"/>, 0—N <see cref="Error"/>
    /// (Spec §15), and 0—N <see cref="Strength"/> (Spec §16) children. None of Decision/Alternative/
    /// Error/Strength have a dedicated <see cref="DbSet{TEntity}"/> (they're accessed only through the
    /// DecisionPoint aggregate root, per <see cref="ClarityDbContext"/>'s doc comment), so this is the
    /// only write path for any of them.
    /// </summary>
    Task AddAggregateAsync(
        DecisionPoint decisionPoint, Decision decision, IReadOnlyList<Alternative> alternatives,
        IReadOnlyList<Error> errors, IReadOnlyList<Strength> strengths,
        CancellationToken cancellationToken = default);
}

public sealed class DecisionPointRepository(ClarityDbContext dbContext) : IDecisionPointRepository
{
    public Task<DecisionPoint?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.DecisionPoints.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<List<DecisionPoint>> GetByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default) =>
        LatestVersionOnly(await dbContext.DecisionPoints
            .Where(d => d.ParticipantId == participantId)
            .OrderBy(d => d.TimestampMs)
            .ToListAsync(cancellationToken));

    public Task<bool> AnyForParticipantAsync(Guid participantId, EngineVersion engineVersion, CancellationToken cancellationToken = default) =>
        dbContext.DecisionPoints.AnyAsync(d => d.ParticipantId == participantId && d.EngineVersion == engineVersion, cancellationToken);

    /// <summary>Keeps the rows of the highest engine version present. Versions are compared numerically in memory: the column holds "1.10.0" style text.</summary>
    internal static List<DecisionPoint> LatestVersionOnly(List<DecisionPoint> decisionPoints)
    {
        if (decisionPoints.Count == 0)
        {
            return decisionPoints;
        }

        var latest = decisionPoints.Max(d => d.EngineVersion);
        return decisionPoints.Where(d => d.EngineVersion == latest).ToList();
    }

    public async Task<Dictionary<Guid, DecisionQualitySummary>> GetQualitySummariesAsync(
        IReadOnlyCollection<Guid> participantIds, CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.DecisionPoints
            .Where(d => participantIds.Contains(d.ParticipantId))
            .Select(d => new { d.ParticipantId, d.EngineVersion, d.Quality.Level, d.Quality.Confidence })
            .ToListAsync(cancellationToken);
        var analyzedIds = await dbContext.ParticipantAnalyses
            .Where(a => participantIds.Contains(a.ParticipantId))
            .Select(a => a.ParticipantId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var summaries = analyzedIds.ToDictionary(
            id => id, _ => new DecisionQualitySummary(0, new Dictionary<DecisionQualityLevel, int>(), null));
        foreach (var participantRows in rows.GroupBy(r => r.ParticipantId))
        {
            var latestVersion = participantRows.Max(r => r.EngineVersion);
            var latest = participantRows.Where(r => r.EngineVersion == latestVersion).ToList();
            summaries[participantRows.Key] = new DecisionQualitySummary(
                latest.Count,
                latest.GroupBy(r => r.Level).ToDictionary(g => g.Key, g => g.Count()),
                latest.Average(r => r.Confidence.Value));
        }

        return summaries;
    }

    public async Task AddAsync(DecisionPoint decisionPoint, CancellationToken cancellationToken = default)
    {
        await dbContext.DecisionPoints.AddAsync(decisionPoint, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddAggregateAsync(
        DecisionPoint decisionPoint, Decision decision, IReadOnlyList<Alternative> alternatives,
        IReadOnlyList<Error> errors, IReadOnlyList<Strength> strengths,
        CancellationToken cancellationToken = default)
    {
        await dbContext.DecisionPoints.AddAsync(decisionPoint, cancellationToken);
        await dbContext.Set<Decision>().AddAsync(decision, cancellationToken);
        await dbContext.Set<Alternative>().AddRangeAsync(alternatives, cancellationToken);
        await dbContext.Set<Error>().AddRangeAsync(errors, cancellationToken);
        await dbContext.Set<Strength>().AddRangeAsync(strengths, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<DecisionPointAggregate>> GetAggregatesByParticipantIdAsync(Guid participantId, CancellationToken cancellationToken = default)
    {
        var decisionPoints = await GetByParticipantIdAsync(participantId, cancellationToken);

        if (decisionPoints.Count == 0)
        {
            return [];
        }

        var decisionPointIds = decisionPoints.Select(d => d.Id).ToList();

        var decisions = await dbContext.Set<Decision>()
            .Where(d => decisionPointIds.Contains(d.DecisionPointId))
            .ToListAsync(cancellationToken);
        var alternatives = await dbContext.Set<Alternative>()
            .Where(a => decisionPointIds.Contains(a.DecisionPointId))
            .ToListAsync(cancellationToken);
        var errors = await dbContext.Set<Error>()
            .Where(e => decisionPointIds.Contains(e.DecisionPointId))
            .ToListAsync(cancellationToken);
        var strengths = await dbContext.Set<Strength>()
            .Where(s => decisionPointIds.Contains(s.DecisionPointId))
            .ToListAsync(cancellationToken);

        return decisionPoints
            .Select(dp => new DecisionPointAggregate(
                dp,
                decisions.SingleOrDefault(d => d.DecisionPointId == dp.Id),
                alternatives.Where(a => a.DecisionPointId == dp.Id).ToList(),
                errors.Where(e => e.DecisionPointId == dp.Id).ToList(),
                strengths.Where(s => s.DecisionPointId == dp.Id).ToList()))
            .ToList();
    }
}
