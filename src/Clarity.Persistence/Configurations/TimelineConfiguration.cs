using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Timeline"/> to <c>ingestion.timelines</c>. <see cref="Timeline.GameEvents"/>
/// and <see cref="Timeline.GameStates"/> are read-only (<c>IReadOnlyList&lt;T&gt;</c>) init
/// collections rather than a settable EF navigation type, and Phase 2 adds no business logic that
/// needs them populated — they are left unmapped here; <see cref="GameEvent"/>/<see cref="GameState"/>
/// are independently queryable by <c>TimelineId</c> via their own configurations/repositories.
/// </summary>
public sealed class TimelineConfiguration : IEntityTypeConfiguration<Timeline>
{
    public void Configure(EntityTypeBuilder<Timeline> builder)
    {
        builder.ToTable("timelines", "ingestion");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.MatchId).IsRequired();
        builder.Property(t => t.FrameIntervalMs).IsRequired();

        builder.Ignore(t => t.GameEvents);
        builder.Ignore(t => t.GameStates);

        builder.HasOne<Match>()
            .WithMany()
            .HasForeignKey(t => t.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.MatchId).IsUnique();
    }
}
