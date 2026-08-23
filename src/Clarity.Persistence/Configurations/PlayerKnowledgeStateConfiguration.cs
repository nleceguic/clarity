using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class PlayerKnowledgeStateConfiguration : IEntityTypeConfiguration<PlayerKnowledgeState>
{
    public void Configure(EntityTypeBuilder<PlayerKnowledgeState> builder)
    {
        builder.ToTable("player_knowledge_states", "analysis");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.ParticipantId).IsRequired();
        builder.Property(s => s.TimestampMs).IsRequired();
        builder.Property(s => s.Subject).IsRequired();
        builder.Property(s => s.State).HasConversion<string>().IsRequired();
        builder.Property(s => s.ValueJson).HasColumnType("jsonb");
        builder.Property(s => s.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(s => s.Source).HasConversion<string>().IsRequired();
        builder.Property(s => s.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.HasOne<Participant>()
            .WithMany()
            .HasForeignKey(s => s.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);

        // Spec §12 explicitly calls out this composite index for the Player Knowledge Engine's
        // per-timestamp lookups.
        builder.HasIndex(s => new { s.ParticipantId, s.TimestampMs }).HasDatabaseName("ix_pks_participant_time");
    }
}
