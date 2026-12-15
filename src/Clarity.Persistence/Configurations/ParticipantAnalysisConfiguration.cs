using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ParticipantAnalysisConfiguration : IEntityTypeConfiguration<ParticipantAnalysis>
{
    public void Configure(EntityTypeBuilder<ParticipantAnalysis> builder)
    {
        builder.ToTable("participant_analyses", "analysis");

        builder.Property(a => a.DecisionEngineVersion).HasConversion(SharedConverters.EngineVersion).HasMaxLength(32);
        builder.Property(a => a.KnowledgeEngineVersion).HasConversion(SharedConverters.EngineVersion).HasMaxLength(32);
        builder.Property(a => a.AnalyzedAtUtc).IsRequired();

        builder.HasKey(a => new { a.ParticipantId, a.DecisionEngineVersion, a.KnowledgeEngineVersion });

        builder.HasOne<Participant>()
            .WithMany()
            .HasForeignKey(a => a.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
