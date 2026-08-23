using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class GameStateConfiguration : IEntityTypeConfiguration<GameState>
{
    public void Configure(EntityTypeBuilder<GameState> builder)
    {
        builder.ToTable("game_states", "ingestion");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.TimelineId).IsRequired();
        builder.Property(s => s.ParticipantId).IsRequired();
        builder.Property(s => s.TimestampMs).IsRequired();
        builder.Property(s => s.Gold).IsRequired();
        builder.Property(s => s.Xp).IsRequired();
        builder.Property(s => s.Cs).IsRequired();
        builder.Property(s => s.Level).IsRequired();

        builder.HasOne<Timeline>()
            .WithMany()
            .HasForeignKey(s => s.TimelineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Participant>()
            .WithMany()
            .HasForeignKey(s => s.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.ParticipantId, s.TimestampMs });
    }
}
