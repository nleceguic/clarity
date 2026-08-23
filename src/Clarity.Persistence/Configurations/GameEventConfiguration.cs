using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class GameEventConfiguration : IEntityTypeConfiguration<GameEvent>
{
    public void Configure(EntityTypeBuilder<GameEvent> builder)
    {
        builder.ToTable("game_events", "ingestion");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TimelineId).IsRequired();
        builder.Property(e => e.TimestampMs).IsRequired();
        builder.Property(e => e.EventType).IsRequired();

        builder.HasOne<Timeline>()
            .WithMany()
            .HasForeignKey(e => e.TimelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.TimelineId, e.TimestampMs });
    }
}
