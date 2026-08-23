using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ChampionRecommendationConfiguration : IEntityTypeConfiguration<ChampionRecommendation>
{
    public void Configure(EntityTypeBuilder<ChampionRecommendation> builder)
    {
        builder.ToTable("champion_recommendations", "champion");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.PlayerProfileId).IsRequired();
        builder.Property(c => c.ChampionProfileId).IsRequired();
        builder.Property(c => c.Bucket).HasConversion<string>().IsRequired();
        builder.Property(c => c.FitScore).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.MetaStrengthScore).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(c => c.Reason).IsRequired();
        builder.Property(c => c.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();
        builder.Property(c => c.GeneratedAtUtc).IsRequired();

        builder.HasOne<ChampionProfile>()
            .WithMany()
            .HasForeignKey(c => c.ChampionProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<PlayerProfile>()
            .WithMany()
            .HasForeignKey(c => c.PlayerProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => c.PlayerProfileId);
    }
}
