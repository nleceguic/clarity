namespace Clarity.Domain.Entities;

/// <summary>A linked Riot account. 1—N <see cref="Match"/> participation via <see cref="Participant"/>.</summary>
public sealed class Account
{
    public required Guid Id { get; init; }
    public required Guid PlayerId { get; init; }
    public required string Puuid { get; init; }
    public required string RiotGameName { get; set; }
    public required string RiotTagLine { get; set; }
    public required string Region { get; init; }
    public bool IsVerified { get; set; }
    public required DateTimeOffset LinkedAtUtc { get; init; }
    public DateTimeOffset? LastSyncedAtUtc { get; set; }
}
