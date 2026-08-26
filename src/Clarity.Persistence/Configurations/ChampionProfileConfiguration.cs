using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ChampionProfileConfiguration : IEntityTypeConfiguration<ChampionProfile>
{
    public void Configure(EntityTypeBuilder<ChampionProfile> builder)
    {
        builder.ToTable("champion_profiles", "champion");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.ChampionId).IsRequired();
        builder.Property(c => c.ChampionName).IsRequired();
        builder.Property(c => c.PatchVersion).IsRequired();
        builder.Property(c => c.MechanicalDifficulty).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.MacroComplexity).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.SkillshotDependency).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.ComboComplexity).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.TeamDependency).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.ScalingCurve).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.SnowballPotential).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.MetaStrength).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.LastReviewedAtUtc).IsRequired();

        builder.HasIndex(c => new { c.ChampionId, c.PatchVersion }).IsUnique();
    }
}
