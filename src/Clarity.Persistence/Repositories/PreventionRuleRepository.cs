using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IPreventionRuleRepository
{
    Task<PreventionRule?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default);
    Task AddAsync(PreventionRule rule, CancellationToken cancellationToken = default);
}

public sealed class PreventionRuleRepository(ClarityDbContext dbContext) : IPreventionRuleRepository
{
    public Task<PreventionRule?> GetByPatternIdAsync(Guid patternId, CancellationToken cancellationToken = default) =>
        dbContext.PreventionRules.SingleOrDefaultAsync(r => r.PatternId == patternId, cancellationToken);

    public async Task AddAsync(PreventionRule rule, CancellationToken cancellationToken = default)
    {
        await dbContext.PreventionRules.AddAsync(rule, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
