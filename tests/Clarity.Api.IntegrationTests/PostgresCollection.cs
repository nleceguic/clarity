using Xunit;

namespace Clarity.Api.IntegrationTests;

/// <summary>Shares one <see cref="PostgresFixture"/> (one container) across all repository test classes.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
