using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Pattern"/> to Spec §12's <c>profile.patterns</c>. The spec's DDL there ties a
/// pattern directly to <c>players(id)</c>, but Phase 1's Domain Model (§11) — the more
/// authoritative relationship table — states Pattern is N—1 <see cref="PlayerProfile"/>, which is
/// what <see cref="Pattern.PlayerProfileId"/> already follows; that FK is kept as-is rather than
/// renamed to match the illustrative §12 snippet. <see cref="Pattern.Impact"/> is likewise numeric
/// here (REQ-PATTERN-001's "impact score"), not the §12 snippet's literal <c>TEXT</c> — both
/// reconciliations were made in Phase 1 and are carried through unchanged.
/// </summary>
public sealed class PatternConfiguration : IEntityTypeConfiguration<Pattern>
{
    public void Configure(EntityTypeBuilder<Pattern> builder)
    {
        builder.ToTable("patterns", "profile");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.PlayerProfileId).IsRequired();
        builder.Property(p => p.TaxonomyCode).HasConversion<string>().IsRequired();
        builder.Property(p => p.Occurrences).IsRequired();
        builder.Property(p => p.GamesAffected).IsRequired();
        builder.Property(p => p.GamesSampled).IsRequired();
        builder.Property(p => p.Trend).HasConversion<string>().IsRequired();
        builder.Property(p => p.Impact).HasColumnType("numeric(6,3)").IsRequired();
        builder.Property(p => p.Confidence).HasColumnType("numeric(4,3)");

        builder.HasOne<PlayerProfile>()
            .WithMany()
            .HasForeignKey(p => p.PlayerProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<RootCause>()
            .WithOne()
            .HasForeignKey<Pattern>(p => p.RootCauseId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<PreventionRule>()
            .WithOne()
            .HasForeignKey<Pattern>(p => p.PreventionRuleId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(p => p.PlayerProfileId);
        builder.HasIndex(p => p.TaxonomyCode);
    }
}
