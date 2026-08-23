using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class DecisionConfiguration : IEntityTypeConfiguration<Decision>
{
    public void Configure(EntityTypeBuilder<Decision> builder)
    {
        builder.ToTable("decisions", "analysis");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.DecisionPointId).IsRequired();
        builder.Property(d => d.ActionDescription).IsRequired();
        builder.Property(d => d.ActionTimestampMs).IsRequired();

        builder.HasOne<DecisionPoint>()
            .WithOne()
            .HasForeignKey<Decision>(d => d.DecisionPointId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => d.DecisionPointId).IsUnique();
    }
}
