using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.ToTable("players", "ingestion");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.DisplayName).IsRequired();
        builder.Property(p => p.CreatedAtUtc).IsRequired();

        builder.HasMany(p => p.Accounts)
            .WithOne()
            .HasForeignKey(a => a.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(p => p.TrainingGoals)
            .WithOne()
            .HasForeignKey(g => g.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(p => p.Profile)
            .WithOne()
            .HasForeignKey<PlayerProfile>(pp => pp.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
