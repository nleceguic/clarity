using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Clarity.Api.IntegrationTests.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class MatchRepositoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task AddAsync_Then_GetByIdAsync_ReturnsTheStoredMatch()
    {
        await using var dbContext = fixture.CreateDbContext();
        var repository = new MatchRepository(dbContext);

        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"NA1_{Guid.CreateVersion7()}",
            GameVersion = "15.16.1",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };

        await repository.AddAsync(match, "{}", "{}");

        var retrieved = await repository.GetByIdAsync(match.Id);

        Assert.NotNull(retrieved);
        Assert.Equal(match.RiotMatchId, retrieved.RiotMatchId);
        Assert.Equal(match.GameVersion, retrieved.GameVersion);
        Assert.Equal(match.QueueId, retrieved.QueueId);
        Assert.Equal(match.DurationSeconds, retrieved.DurationSeconds);
    }

    [Fact]
    public async Task GetByRiotMatchIdAsync_ReturnsTheStoredMatch()
    {
        await using var dbContext = fixture.CreateDbContext();
        var repository = new MatchRepository(dbContext);

        var riotMatchId = $"NA1_{Guid.CreateVersion7()}";
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = riotMatchId,
            GameVersion = "15.16.1",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1500,
        };

        await repository.AddAsync(match, "{}", "{}");

        var retrieved = await repository.GetByRiotMatchIdAsync(riotMatchId);

        Assert.NotNull(retrieved);
        Assert.Equal(match.Id, retrieved.Id);
    }

    [Fact]
    public async Task MatchesTable_HasExpectedSchemaAndIndexes()
    {
        await using var dbContext = fixture.CreateDbContext();
        await using var connection = dbContext.Database.GetDbConnection();
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                select column_name, data_type
                from information_schema.columns
                where table_schema = 'ingestion' and table_name = 'matches'
                order by column_name
                """;

            await using var reader = await command.ExecuteReaderAsync();
            var columns = new Dictionary<string, string>();
            while (await reader.ReadAsync())
            {
                columns[reader.GetString(0)] = reader.GetString(1);
            }

            Assert.Equal("timestamp with time zone", columns["game_start_utc"]);
            Assert.Equal("jsonb", columns["raw_match_json"]);
            Assert.Equal("jsonb", columns["raw_timeline_json"]);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                select indexname
                from pg_indexes
                where schemaname = 'ingestion' and tablename = 'matches'
                """;

            await using var reader = await command.ExecuteReaderAsync();
            var indexNames = new List<string>();
            while (await reader.ReadAsync())
            {
                indexNames.Add(reader.GetString(0));
            }

            Assert.Contains("ix_matches_start", indexNames);
        }
    }
}
