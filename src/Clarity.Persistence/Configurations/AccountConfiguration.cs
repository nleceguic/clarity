using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts", "ingestion");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.PlayerId).IsRequired();
        builder.Property(a => a.Puuid).IsRequired();
        builder.Property(a => a.RiotGameName).IsRequired();
        builder.Property(a => a.RiotTagLine).IsRequired();
        builder.Property(a => a.Region).IsRequired();
        builder.Property(a => a.IsVerified).IsRequired();
        builder.Property(a => a.LinkedAtUtc).IsRequired();
        builder.Property(a => a.SummonerLevel).IsRequired();
        builder.Property(a => a.CurrentRankTier);
        builder.Property(a => a.CurrentRankDivision);
        builder.Property(a => a.CurrentRankLeaguePoints);

        builder.HasIndex(a => a.Puuid).IsUnique();
    }
}
