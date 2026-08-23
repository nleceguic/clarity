using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class DuoProfileConfiguration : IEntityTypeConfiguration<DuoProfile>
{
    public void Configure(EntityTypeBuilder<DuoProfile> builder)
    {
        builder.ToTable("duo_profiles", "profile");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.PlayerAId).IsRequired();
        builder.Property(d => d.PlayerBId).IsRequired();
        builder.Property(d => d.SharedDecisionPointIds)
            .HasConversion(SharedConverters.MutableGuidListToJson)
            .HasColumnName("shared_decision_point_ids")
            .HasColumnType("jsonb");
        builder.Property(d => d.CreatedAtUtc).IsRequired();

        builder.HasIndex(d => new { d.PlayerAId, d.PlayerBId }).IsUnique();
    }
}
