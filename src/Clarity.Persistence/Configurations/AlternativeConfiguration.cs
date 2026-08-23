using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class AlternativeConfiguration : IEntityTypeConfiguration<Alternative>
{
    public void Configure(EntityTypeBuilder<Alternative> builder)
    {
        builder.ToTable("alternatives", "analysis");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.DecisionPointId).IsRequired();
        builder.Property(a => a.Description).IsRequired();
        builder.Property(a => a.CounterfactualValue).HasColumnType("numeric(6,3)").IsRequired();
        builder.Property(a => a.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(a => a.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.HasOne<DecisionPoint>()
            .WithMany()
            .HasForeignKey(a => a.DecisionPointId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => a.DecisionPointId);
    }
}
