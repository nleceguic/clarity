using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class PlayerProfileConfiguration : IEntityTypeConfiguration<PlayerProfile>
{
    public void Configure(EntityTypeBuilder<PlayerProfile> builder)
    {
        builder.ToTable("player_profiles", "profile");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.PlayerId).IsRequired();
        builder.Property(p => p.WinRate).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(p => p.AverageKda).HasColumnType("numeric(6,2)").IsRequired();
        builder.Property(p => p.AverageCsPerMinute).HasColumnType("numeric(6,2)").IsRequired();
        builder.Property(p => p.AverageGoldPerMinute).HasColumnType("numeric(8,2)").IsRequired();
        builder.Property(p => p.AverageXpPerMinute).HasColumnType("numeric(8,2)").IsRequired();
        builder.Property(p => p.AggressionScore).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(p => p.RiskTolerance).HasColumnType("numeric(5,4)").IsRequired();
        builder.Property(p => p.LastUpdatedAtUtc).IsRequired();

        builder.HasIndex(p => p.PlayerId).IsUnique();
    }
}
