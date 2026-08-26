using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class AiCoachInteractionConfiguration : IEntityTypeConfiguration<AiCoachInteraction>
{
    public void Configure(EntityTypeBuilder<AiCoachInteraction> builder)
    {
        builder.ToTable("ai_coach_interactions", "profile");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.PlayerId).IsRequired();
        builder.Property(i => i.Question).IsRequired();
        builder.Property(i => i.Response).IsRequired();
        builder.Property(i => i.CitedInsightIds)
            .HasConversion(SharedConverters.GuidListToJson)
            .HasColumnName("cited_insight_ids")
            .HasColumnType("jsonb");
        builder.Property(i => i.GuardrailFallbackUsed).IsRequired();
        builder.Property(i => i.CreatedAtUtc).IsRequired();

        builder.HasOne<Player>()
            .WithMany()
            .HasForeignKey(i => i.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => i.PlayerId);
        builder.HasIndex(i => i.CreatedAtUtc);
    }
}
