using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Clarity.Persistence;

/// <summary>
/// Design-time-only factory used by <c>dotnet ef</c> to construct <see cref="ClarityDbContext"/>
/// for migration generation. Clarity.Api does not register <see cref="ClarityDbContext"/> in its
/// DI container yet (Phase 2 adds no API/runtime wiring) — this is the tooling entry point EF
/// Core's CLI needs in the absence of that, never used at application runtime.
/// </summary>
public sealed class ClarityDbContextFactory : IDesignTimeDbContextFactory<ClarityDbContext>
{
    public ClarityDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("CLARITY_DB_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=clarity;Username=clarity;Password=changeme";

        var optionsBuilder = new DbContextOptionsBuilder<ClarityDbContext>()
            .UseClarityDefaults(connectionString);

        return new ClarityDbContext(optionsBuilder.Options);
    }
}
