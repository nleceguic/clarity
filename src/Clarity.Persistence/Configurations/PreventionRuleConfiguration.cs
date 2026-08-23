using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class PreventionRuleConfiguration : IEntityTypeConfiguration<PreventionRule>
{
    public void Configure(EntityTypeBuilder<PreventionRule> builder)
    {
        builder.ToTable("prevention_rules", "profile");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.PatternId).IsRequired();
        builder.Property(r => r.Description).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();

        builder.HasOne<TrainingGoal>()
            .WithOne()
            .HasForeignKey<PreventionRule>(r => r.ActiveTrainingGoalId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(r => r.PatternId).IsUnique();
    }
}
