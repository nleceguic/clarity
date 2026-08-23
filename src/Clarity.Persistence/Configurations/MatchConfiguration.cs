using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Match"/> to Spec §12's <c>ingestion.matches</c> table. The spec's DDL also
/// carries <c>raw_match_json</c>/<c>raw_timeline_json</c> JSONB columns holding the immutable,
/// as-returned-by-Riot payloads — Phase 1 deliberately kept those off the Domain entity (raw
/// payload storage is an Ingestion/Persistence concern, not Domain), so they are mapped here as
/// shadow properties: real columns Ingestion can write to from Phase 6 onward, with no
/// corresponding C# property on <see cref="Match"/> today.
/// </summary>
public sealed class MatchConfiguration : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> builder)
    {
        builder.ToTable("matches", "ingestion");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.RiotMatchId).IsRequired();
        builder.Property(m => m.GameVersion).IsRequired();
        builder.Property(m => m.QueueId).IsRequired();
        builder.Property(m => m.GameStartUtc).IsRequired();
        builder.Property(m => m.DurationSeconds).IsRequired();

        builder.Property<string?>("RawMatchJson").HasColumnName("raw_match_json").HasColumnType("jsonb");
        builder.Property<string?>("RawTimelineJson").HasColumnName("raw_timeline_json").HasColumnType("jsonb");

        builder.HasIndex(m => m.RiotMatchId).IsUnique();
        builder.HasIndex(m => m.GameStartUtc).HasDatabaseName("ix_matches_start");
    }
}
