namespace Clarity.Domain.Entities;

/// <summary>1—N <see cref="Account"/>; 1—1 <see cref="PlayerProfile"/>; 1—N <see cref="TrainingGoal"/>.</summary>
public sealed class Player
{
    public required Guid Id { get; init; }
    public required string DisplayName { get; set; }
    public required DateTimeOffset CreatedAtUtc { get; init; }
    public List<Account> Accounts { get; init; } = [];
    public List<TrainingGoal> TrainingGoals { get; init; } = [];
    public PlayerProfile? Profile { get; set; }
}
