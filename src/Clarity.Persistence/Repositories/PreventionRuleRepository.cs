using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPreventionRuleRepository
{
    Task<PreventionRule?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default);

    /// <summary>By the rule's own id — needed once a rule is referenced by id rather than by its originating pattern (Phase 14's Training API: adopting a rule as a goal, or showing a goal's rule).</summary>
    Task<PreventionRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(PreventionRule rule, CancellationToken cancellationToken = default);
}

public sealed class PreventionRuleRepository(ClarityDbContext dbContext) : IPreventionRuleRepository
{
    public Task<PreventionRule?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default) =>
        dbContext.PreventionRules.SingleOrDefaultAsync(r => r.PatternId == patternId, cancellationToken);

    public Task<PreventionRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.PreventionRules.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task AddAsync(PreventionRule rule, CancellationToken cancellationToken = default)
    {
        await dbContext.PreventionRules.AddAsync(rule, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
