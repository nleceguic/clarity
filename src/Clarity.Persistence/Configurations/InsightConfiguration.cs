using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class InsightConfiguration : IEntityTypeConfiguration<Insight>
{
    public void Configure(EntityTypeBuilder<Insight> builder)
    {
        builder.ToTable("insights", "analysis");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.MatchId).IsRequired();
        builder.Property(i => i.ParticipantId).IsRequired();
        builder.Property(i => i.Summary).IsRequired();
        builder.Property(i => i.Classification).HasConversion<string>().IsRequired();
        builder.Property(i => i.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(i => i.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();
        builder.Property(i => i.CreatedAtUtc).IsRequired();

        builder.HasOne<Match>()
            .WithMany()
            .HasForeignKey(i => i.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Participant>()
            .WithMany()
            .HasForeignKey(i => i.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<DecisionPoint>()
            .WithMany()
            .HasForeignKey(i => i.DecisionPointId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(i => i.ParticipantId);
    }
}
