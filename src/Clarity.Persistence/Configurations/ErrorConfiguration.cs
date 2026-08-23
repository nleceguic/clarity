using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ErrorConfiguration : IEntityTypeConfiguration<Error>
{
    public void Configure(EntityTypeBuilder<Error> builder)
    {
        builder.ToTable("errors", "analysis");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.DecisionPointId).IsRequired();
        builder.Property(e => e.TaxonomyCode).HasConversion<string>().IsRequired();
        builder.Property(e => e.Severity).IsRequired();
        builder.Property(e => e.EvidenceEventIds)
            .HasConversion(SharedConverters.GuidListToJson)
            .HasColumnName("evidence_json")
            .HasColumnType("jsonb");
        builder.Property(e => e.ProbableCause);
        builder.Property(e => e.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(e => e.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.HasOne<DecisionPoint>()
            .WithMany()
            .HasForeignKey(e => e.DecisionPointId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.DecisionPointId);
        builder.HasIndex(e => e.TaxonomyCode);
    }
}
