using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class TrainingGoalConfiguration : IEntityTypeConfiguration<TrainingGoal>
{
    public void Configure(EntityTypeBuilder<TrainingGoal> builder)
    {
        builder.ToTable("training_goals", "profile");

        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();

        builder.Property(g => g.PlayerId).IsRequired();
        builder.Property(g => g.Description).IsRequired();
        builder.Property(g => g.TargetMetricDescription).IsRequired();
        builder.Property(g => g.CreatedAtUtc).IsRequired();
        builder.Property(g => g.IsAchieved).IsRequired();

        builder.HasOne<PreventionRule>()
            .WithMany()
            .HasForeignKey(g => g.PreventionRuleId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(g => g.PlayerId);
    }
}
