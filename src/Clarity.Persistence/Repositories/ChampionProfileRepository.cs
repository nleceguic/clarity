using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence.Repositories;

public interface IChampionProfileRepository
{
    Task<ChampionProfile?> GetByChampionAndPatchAsync(int championId, string patchVersion, CancellationToken cancellationToken = default);

    /// <summary>By the profile's own row id — <see cref="Domain.Entities.ChampionRecommendation.ChampionProfileId"/> FKs to this, and the Champions API (Phase 14) needs the champion's display name for each recommendation.</summary>
    Task<ChampionProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(ChampionProfile profile, CancellationToken cancellationToken = default);

    /// <summary>Inserts, or updates in place (<see cref="ChampionProfile"/> is a mutable class), the row for (ChampionId, PatchVersion) — lets <c>ChampionReferenceData</c> reseeding be idempotent across repeated runs.</summary>
    Task UpsertAsync(ChampionProfile profile, CancellationToken cancellationToken = default);
}

public sealed class ChampionProfileRepository(ClarityDbContext dbContext) : IChampionProfileRepository
{
    public Task<ChampionProfile?> GetByChampionAndPatchAsync(int championId, string patchVersion, CancellationToken cancellationToken = default) =>
        dbContext.ChampionProfiles.SingleOrDefaultAsync(
            c => c.ChampionId == championId && c.PatchVersion == patchVersion,
            cancellationToken);

    public Task<ChampionProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.ChampionProfiles.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task AddAsync(ChampionProfile profile, CancellationToken cancellationToken = default)
    {
        await dbContext.ChampionProfiles.AddAsync(profile, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertAsync(ChampionProfile profile, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ChampionProfiles.SingleOrDefaultAsync(
            c => c.ChampionId == profile.ChampionId && c.PatchVersion == profile.PatchVersion,
            cancellationToken);

        if (existing is null)
        {
            await dbContext.ChampionProfiles.AddAsync(profile, cancellationToken);
        }
        else
        {
            // Update tracked fields in place rather than CurrentValues.SetValues(profile) — the
            // incoming profile carries its own freshly-generated Id, and SetValues would try (and
            // fail) to overwrite the existing row's primary key.
            existing.ChampionName = profile.ChampionName;
            existing.MechanicalDifficulty = profile.MechanicalDifficulty;
            existing.MacroComplexity = profile.MacroComplexity;
            existing.SkillshotDependency = profile.SkillshotDependency;
            existing.ComboComplexity = profile.ComboComplexity;
            existing.TeamDependency = profile.TeamDependency;
            existing.ScalingCurve = profile.ScalingCurve;
            existing.SnowballPotential = profile.SnowballPotential;
            existing.MetaStrength = profile.MetaStrength;
            existing.LastReviewedAtUtc = profile.LastReviewedAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
