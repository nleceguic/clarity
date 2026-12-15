using System.Text.Json;
using System.Text.Json.Serialization;
using Clarity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clarity.Persistence.Configurations;

public sealed class AnalysisRunConfiguration : IEntityTypeConfiguration<AnalysisRun>
{
    /// <summary>SQL filter shared by the two "one active run" partial unique indexes. Must list exactly <see cref="AnalysisRun.ActiveStatuses"/>.</summary>
    public const string ActiveStatusFilter = "status IN ('Queued', 'Fetching', 'Analyzing')";

    public const string OneActiveRunPerAccountIndex = "ux_analysis_runs_active_account";
    public const string OneActiveRecomputePerPlayerIndex = "ux_analysis_runs_active_recompute_player";

    private static readonly JsonSerializerOptions FailureJsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    public void Configure(EntityTypeBuilder<AnalysisRun> builder)
    {
        builder.ToTable("analysis_runs", "analysis");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.PlayerId).IsRequired();
        builder.Property(r => r.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(r => r.CurrentStep).HasConversion<string>().HasMaxLength(40);
        builder.Property(r => r.ErrorCode).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Failures)
            .HasConversion(
                v => JsonSerializer.Serialize(v, FailureJsonOptions),
                v => JsonSerializer.Deserialize<List<AnalysisRunFailure>>(v, FailureJsonOptions) ?? new List<AnalysisRunFailure>(),
                new ValueComparer<IReadOnlyList<AnalysisRunFailure>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, f) => HashCode.Combine(hash, f.GetHashCode())),
                    v => v.ToList()))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.UpdatedAtUtc).IsRequired();
        builder.Ignore(r => r.IsActive);

        builder.HasOne<Player>()
            .WithMany()
            .HasForeignKey(r => r.PlayerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(r => r.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.PlayerId, "ix_analysis_runs_player_id");

        // Partial unique indexes: a second active run for the same scope fails to insert, so two
        // concurrent requests can never both start one (see AnalysisRunRepository.TryAddAsync).
        builder.HasIndex(r => r.AccountId, OneActiveRunPerAccountIndex)
            .HasDatabaseName(OneActiveRunPerAccountIndex)
            .IsUnique()
            .HasFilter(ActiveStatusFilter);
        builder.HasIndex(r => r.PlayerId, OneActiveRecomputePerPlayerIndex)
            .HasDatabaseName(OneActiveRecomputePerPlayerIndex)
            .IsUnique()
            .HasFilter($"kind = 'Recompute' AND {ActiveStatusFilter}");
    }
}
