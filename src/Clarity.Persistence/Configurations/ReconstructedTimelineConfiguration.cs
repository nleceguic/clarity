using Clarity.Domain.Entities;
using Clarity.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ReconstructedTimelineConfiguration : IEntityTypeConfiguration<ReconstructedTimeline>
{
    public void Configure(EntityTypeBuilder<ReconstructedTimeline> builder)
    {
        builder.ToTable("reconstructed_timelines", "analysis");

        builder.HasKey(r => r.MatchId);
        builder.Property(r => r.MatchId).ValueGeneratedNever();

        builder.Property(r => r.EngineVersion).IsRequired();
        builder.Property(r => r.ParticipantFramesJson).IsRequired().HasColumnType("jsonb");
        builder.Property(r => r.NormalizedEventsJson).IsRequired().HasColumnType("jsonb");
        builder.Property(r => r.ComputedAtUtc).IsRequired();

        builder.HasOne<Match>()
            .WithMany()
            .HasForeignKey(r => r.MatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
