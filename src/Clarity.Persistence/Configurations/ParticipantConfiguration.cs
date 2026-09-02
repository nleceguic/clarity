using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class ParticipantConfiguration : IEntityTypeConfiguration<Participant>
{
    public void Configure(EntityTypeBuilder<Participant> builder)
    {
        builder.ToTable("participants", "ingestion");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.MatchId).IsRequired();
        builder.Property(p => p.AccountId).IsRequired();
        builder.Property(p => p.Puuid).IsRequired();
        builder.Property(p => p.ChampionId).IsRequired();
        builder.Property(p => p.ChampionName).IsRequired();
        builder.Property(p => p.TeamId).IsRequired();
        builder.Property(p => p.Role).HasConversion<string>().IsRequired();
        builder.Property(p => p.Win).IsRequired();

        builder.HasOne<Match>()
            .WithMany()
            .HasForeignKey(p => p.MatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.MatchId, p.Puuid }).IsUnique();
    }
}
