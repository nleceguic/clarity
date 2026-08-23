using Clarity.Domain.Entities;
using Clarity.Persistence.ValueConversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class RootCauseConfiguration : IEntityTypeConfiguration<RootCause>
{
    public void Configure(EntityTypeBuilder<RootCause> builder)
    {
        builder.ToTable("root_causes", "profile");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.PatternId).IsRequired();
        builder.Property(r => r.CauseDescription).IsRequired();
        builder.Property(r => r.Classification).HasConversion<string>().IsRequired();
        builder.Property(r => r.Confidence).HasConversion(SharedConverters.Confidence).HasColumnType("numeric(3,2)").IsRequired();
        builder.Property(r => r.EngineVersion).HasConversion(SharedConverters.EngineVersion).IsRequired();

        builder.HasIndex(r => r.PatternId).IsUnique();
    }
}
