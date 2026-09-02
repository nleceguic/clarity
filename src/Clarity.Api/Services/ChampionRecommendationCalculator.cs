using Clarity.ChampionAdvisor;
using Clarity.Domain.Entities;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence.Repositories;

namespace Clarity.Api.Services;

public interface IChampionRecommendationCalculator
{
    /// <summary>Regenerates every <see cref="ChampionRecommendation"/> for a player (Spec §18.2) from
    /// their current performance/style profile against the seeded champion reference set. Returns
    /// false (logged, not thrown) if the player has no analyzed matches yet.</summary>
    Task<bool> RecomputeAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default);
}

/// <summary>
/// The missing "Phase 14+ caller" for <see cref="FitScoreEngine"/>/<see cref="RecommendationBucketer"/>
/// (Spec §18.2) — reuses <see cref="IPlayerProfileCalculator"/>'s already-computed performance/style
/// profile rather than re-deriving it, and runs the deterministic Fit Score formula against every
/// seeded <see cref="ChampionProfile"/>. On-demand duplicate of what a batch Worker job would do,
/// matching this file's siblings (<see cref="MatchAnalysisRunner"/>, <see cref="PlayerAnalysisRunner"/>,
/// <see cref="PlayerProfileCalculator"/>).
/// </summary>
public sealed class ChampionRecommendationCalculator(
    IPlayerProfileCalculator playerProfileCalculator,
    IPlayerProfileRepository playerProfileRepository,
    IChampionProfileRepository championProfileRepository,
    IChampionRecommendationRepository championRecommendationRepository,
    ILogger<ChampionRecommendationCalculator> logger) : IChampionRecommendationCalculator
{
    public static readonly EngineVersion CurrentEngineVersion = new(1, 0, 0);

    public async Task<bool> RecomputeAsync(Guid playerId, string locale = "en", CancellationToken cancellationToken = default)
    {
        var computed = await playerProfileCalculator.ComputeProfilesAsync(playerId, cancellationToken);
        if (computed is null)
        {
            return false;
        }

        var playerProfile = await playerProfileRepository.GetByPlayerIdAsync(playerId, cancellationToken);
        if (playerProfile is null)
        {
            logger.LogInformation("Player {PlayerId} has no PlayerProfile row yet — skipping champion recommendations.", playerId);
            return false;
        }

        var (performance, style) = computed.Value;

        var championProfiles = new List<ChampionProfile>();
        foreach (var reference in ChampionReferenceData.Champions)
        {
            var profile = await championProfileRepository.GetByChampionAndPatchAsync(
                reference.ChampionId, ChampionReferenceData.CurrentPatchVersion, cancellationToken);
            if (profile is not null)
            {
                championProfiles.Add(profile);
            }
        }

        if (championProfiles.Count == 0)
        {
            logger.LogWarning("No seeded ChampionProfile rows found for patch {Patch} — skipping champion recommendations.", ChampionReferenceData.CurrentPatchVersion);
            return false;
        }

        await championRecommendationRepository.DeleteByPlayerProfileIdAsync(playerProfile.Id, cancellationToken);

        var generatedAtUtc = DateTimeOffset.UtcNow;
        foreach (var championProfile in championProfiles)
        {
            var characteristics = new ChampionAdvisor.Models.ChampionCharacteristics
            {
                ChampionId = championProfile.ChampionId,
                ChampionName = championProfile.ChampionName,
                PatchVersion = championProfile.PatchVersion,
                MechanicalDifficulty = championProfile.MechanicalDifficulty,
                MacroComplexity = championProfile.MacroComplexity,
                SkillshotDependency = championProfile.SkillshotDependency,
                ComboComplexity = championProfile.ComboComplexity,
                TeamDependency = championProfile.TeamDependency,
                ScalingCurve = championProfile.ScalingCurve,
                SnowballPotential = championProfile.SnowballPotential,
                MetaStrength = championProfile.MetaStrength,
            };

            var fitScore = FitScoreEngine.Compute(performance, style, characteristics);
            var classified = RecommendationBucketer.Classify(fitScore, championProfile.ChampionName, locale);

            await championRecommendationRepository.AddAsync(new ChampionRecommendation
            {
                Id = Guid.CreateVersion7(),
                PlayerProfileId = playerProfile.Id,
                ChampionProfileId = championProfile.Id,
                Bucket = classified.Bucket,
                FitScore = classified.FitScore,
                MetaStrengthScore = classified.MetaStrengthScore,
                Reason = classified.Reason,
                EngineVersion = CurrentEngineVersion,
                GeneratedAtUtc = generatedAtUtc,
            }, cancellationToken);
        }

        logger.LogInformation(
            "Generated {Count} champion recommendations for player {PlayerId}.", championProfiles.Count, playerId);
        return true;
    }
}
