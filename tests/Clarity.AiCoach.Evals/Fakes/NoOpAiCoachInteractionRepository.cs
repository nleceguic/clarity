using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.AiCoach.Evals.Fakes;

/// <summary>The eval harness runs offline (Spec §27 point 8's golden dataset, not a live player) — nothing to persist against a real player, so recorded interactions are simply kept in memory for inspection rather than written to a real database.</summary>
internal sealed class NoOpAiCoachInteractionRepository : IAiCoachInteractionRepository
{
    public List<AiCoachInteraction> Recorded { get; } = [];

    public Task<List<AiCoachInteraction>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Recorded.Where(r => r.PlayerId == playerId).ToList());

    public Task AddAsync(AiCoachInteraction interaction, CancellationToken cancellationToken = default)
    {
        Recorded.Add(interaction);
        return Task.CompletedTask;
    }
}
