using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clarity.Ingestion.RiotApi.Models;

/// <summary>
/// Match-V5 Challenges block (Spec §8.1: "100+ derived stats"). Modeling all of them is not
/// feasible to keep verified against Riot's live, versioned schema — this covers the
/// well-documented, stable fields Clarity's analysis engine actually needs, and captures every
/// other field Riot sends via <see cref="AdditionalChallenges"/> so an unmodeled field never
/// breaks deserialization or silently drops data.
/// </summary>
public sealed record ChallengesDto
{
    public double Kda { get; init; }

    public double KillParticipation { get; init; }

    public double DamagePerMinute { get; init; }

    public double GoldPerMinute { get; init; }

    public double VisionScorePerMinute { get; init; }

    public int SoloKills { get; init; }

    public double JungleCsBefore10Minutes { get; init; }

    public int LaneMinionsFirst10Minutes { get; init; }

    public int ControlWardsPlaced { get; init; }

    public int WardTakedowns { get; init; }

    public int WardTakedownsBefore20M { get; init; }

    public int TurretPlatesTaken { get; init; }

    public int DragonTakedowns { get; init; }

    public int RiftHeraldTakedowns { get; init; }

    public int BaronTakedowns { get; init; }

    public double TeamDamagePercentage { get; init; }

    public double DamageTakenOnTeamPercentage { get; init; }

    public int SkillshotsHit { get; init; }

    public int SkillshotsDodged { get; init; }

    public int SaveAllyFromDeath { get; init; }

    public int KillAfterHiddenWithAlly { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalChallenges { get; init; }
}
