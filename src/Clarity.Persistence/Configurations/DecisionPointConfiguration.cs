using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

/// <summary>
/// Maps <see cref="DecisionPoint"/> to Spec §12's <c>analysis.decision_points</c>. The spec's DDL
/// gives decision_points exactly one <c>confidence</c> column, but Phase 1's <see cref="Clarity.Domain.ValueObjects.DecisionQuality"/>
/// value object always carries its own <see cref="Clarity.Domain.ValueObjects.Confidence"/> alongside the
/// row-level one on <see cref="DecisionPoint.Confidence"/> — rather than silently dropping that
/// second value, it is persisted in an additional <c>quality_confidence</c> column (see Phase 2 report).
/// </summary>
public sealed class DecisionPointConfiguration : IEntityTypeConfiguration<DecisionPoint>
{
    public void Configure(EntityTypeBuilder<DecisionPoint> builder)
    {
        builder.ToTable("decision_points", "analysis");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.ParticipantId).IsRequired();
        builder.Property(d => d.TimestampMs).IsRequired();
        builder.Property(d => d.Type).HasConversion<string>().IsRequired();
        builder.Property(d => d.ObservableScore).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(4,3)").IsRequired();
        builder.Property(d => d.TrueStateScore).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(4,3)").IsRequired();
        builder.Property(d => d.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(d => d.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.OwnsOne(d => d.Quality, quality =>
        {
            quality.Property(q => q.Level).HasColumnName("quality").HasConversion<string>().IsRequired();
            quality.Property(q => q.Confidence)
                .HasColumnName("quality_confidence")
                .HasConversion(SharedConverters.Confidence)
                .HasColumnType("numeric(3,2)")
                .IsRequired();
        });

        builder.HasOne<Participant>()
            .WithMany()
            .HasForeignKey(d => d.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => new { d.ParticipantId, d.TimestampMs });
    }
}
