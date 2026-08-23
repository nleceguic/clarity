using Microsoft.EntityFrameworkCore;

namespace Clarity.Persistence;

/// <summary>
/// Centralizes how a <see cref="ClarityDbContext"/> is configured, so every call site (the
/// design-time factory, test fixtures, and eventually the Api/Worker composition roots) maps
/// onto the same Postgres provider + snake_case naming convention rather than each repeating it.
/// Without <c>UseSnakeCaseNamingConvention</c>, EF Core keeps C# PascalCase property names as
/// quoted, case-sensitive column identifiers (e.g. "GameStartUtc") instead of Spec §12's
/// snake_case columns (game_start_utc) — this is what makes every unnamed property match the spec.
/// </summary>
public static class ClarityDbContextOptionsBuilderExtensions
{
    public static DbContextOptionsBuilder<ClarityDbContext> UseClarityDefaults(
        this DbContextOptionsBuilder<ClarityDbContext> optionsBuilder,
        string connectionString)
    {
        return (DbContextOptionsBuilder<ClarityDbContext>)optionsBuilder
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();
    }
}
