using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class StrengthConfiguration : IEntityTypeConfiguration<Strength>
{
    public void Configure(EntityTypeBuilder<Strength> builder)
    {
        builder.ToTable("strengths", "analysis");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.DecisionPointId).IsRequired();
        builder.Property(s => s.Category).IsRequired();
        builder.Property(s => s.EvidenceEventIds)
            .HasConversion(SharedConverters.GuidListToJson)
            .HasColumnName("evidence_json")
            .HasColumnType("jsonb");
        builder.Property(s => s.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(s => s.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.HasOne<DecisionPoint>()
            .WithMany()
            .HasForeignKey(s => s.DecisionPointId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => s.DecisionPointId);
    }
}
