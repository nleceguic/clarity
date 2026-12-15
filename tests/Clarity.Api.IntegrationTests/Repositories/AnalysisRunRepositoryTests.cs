using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Persistence.Repositories;
using Xunit;

namespace Clarity.Api.IntegrationTests.Repositories;

[Collection(PostgresCollection.Name)]
public sealed class AnalysisRunRepositoryTests(PostgresFixture fixture)
{
    private async Task<(Guid PlayerId, Guid AccountId)> SeedAccountAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Run Repo Test", Email = $"run-repo-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = $"run-repo-{Guid.NewGuid()}",
            RiotGameName = "Faded Sky",
            RiotTagLine = "EUW",
            Region = "euw1",
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync();
        return (player.Id, account.Id);
    }

    private static AnalysisRun NewRun(Guid playerId, Guid? accountId, AnalysisRunKind kind = AnalysisRunKind.Sync) => new()
    {
        Id = Guid.CreateVersion7(),
        PlayerId = playerId,
        AccountId = accountId,
        Kind = kind,
        RequestedMatchCount = kind == AnalysisRunKind.Sync ? 20 : 0,
        Status = AnalysisRunStatus.Queued,
        CreatedAtUtc = DateTimeOffset.UtcNow,
        UpdatedAtUtc = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task TryAddAsync_SecondActiveRunForTheSameAccount_IsRejected()
    {
        var (playerId, accountId) = await SeedAccountAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AnalysisRunRepository(dbContext);
        var first = NewRun(playerId, accountId);

        Assert.True(await repository.TryAddAsync(first));
        Assert.False(await repository.TryAddAsync(NewRun(playerId, accountId)));

        var active = await repository.GetActiveForAccountAsync(accountId);
        Assert.Equal(first.Id, active!.Id);
    }

    [Fact]
    public async Task TryAddAsync_AfterTheActiveRunEnded_AcceptsANewRun()
    {
        var (playerId, accountId) = await SeedAccountAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AnalysisRunRepository(dbContext);
        var first = NewRun(playerId, accountId);
        await repository.TryAddAsync(first);

        Assert.True(await repository.MarkFailedAsync(first.Id, AnalysisRunErrorCode.Interrupted, DateTimeOffset.UtcNow));

        Assert.True(await repository.TryAddAsync(NewRun(playerId, accountId)));
    }

    [Fact]
    public async Task TryAddAsync_OneActiveRecomputePerPlayer_IndependentOfSyncRuns()
    {
        var (playerId, accountId) = await SeedAccountAsync();
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AnalysisRunRepository(dbContext);

        Assert.True(await repository.TryAddAsync(NewRun(playerId, accountId)));
        Assert.True(await repository.TryAddAsync(NewRun(playerId, null, AnalysisRunKind.Recompute)));
        Assert.False(await repository.TryAddAsync(NewRun(playerId, null, AnalysisRunKind.Recompute)));
        Assert.NotNull(await repository.GetActiveRecomputeForPlayerAsync(playerId));
    }

    [Fact]
    public async Task SaveProgressAsync_RoundTripsEveryField()
    {
        var (playerId, accountId) = await SeedAccountAsync();
        var run = NewRun(playerId, accountId);
        await using (var dbContext = fixture.CreateDbContext())
        {
            await new AnalysisRunRepository(dbContext).TryAddAsync(run);
        }

        run.Status = AnalysisRunStatus.Analyzing;
        run.CurrentStep = AnalysisRunStep.AnalyzingMatches;
        run.MatchesTotal = 20;
        run.MatchesFetched = 18;
        run.MatchesSkipped = 1;
        run.MatchesToAnalyze = 17;
        run.MatchesAnalyzed = 4;
        run.MatchesFailed = 2;
        run.Failures = [new(AnalysisRunFailureStage.FetchMatch, "EUW1_1"), new(AnalysisRunFailureStage.AnalyzeMatch, "EUW1_2")];
        run.StartedAtUtc = DateTimeOffset.UtcNow;
        run.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await using (var dbContext = fixture.CreateDbContext())
        {
            Assert.True(await new AnalysisRunRepository(dbContext).SaveProgressAsync(run));
        }

        await using (var dbContext = fixture.CreateDbContext())
        {
            var stored = await new AnalysisRunRepository(dbContext).GetByIdAsync(run.Id);
            Assert.NotNull(stored);
            Assert.Equal(AnalysisRunStatus.Analyzing, stored.Status);
            Assert.Equal(AnalysisRunStep.AnalyzingMatches, stored.CurrentStep);
            Assert.Equal((20, 18, 1, 17, 4, 2), (stored.MatchesTotal, stored.MatchesFetched, stored.MatchesSkipped, stored.MatchesToAnalyze, stored.MatchesAnalyzed, stored.MatchesFailed));
            Assert.Equal(run.Failures, stored.Failures);
            Assert.NotNull(stored.StartedAtUtc);
        }
    }

    [Fact]
    public async Task SaveProgressAsync_RunNoLongerActive_WritesNothingAndReturnsFalse()
    {
        var (playerId, accountId) = await SeedAccountAsync();
        var run = NewRun(playerId, accountId);
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AnalysisRunRepository(dbContext);
        await repository.TryAddAsync(run);
        await repository.MarkFailedAsync(run.Id, AnalysisRunErrorCode.Interrupted, DateTimeOffset.UtcNow);

        run.Status = AnalysisRunStatus.Fetching;
        Assert.False(await repository.SaveProgressAsync(run));

        var stored = await repository.GetByIdAsync(run.Id);
        Assert.Equal(AnalysisRunStatus.Failed, stored!.Status);
        Assert.Equal(AnalysisRunErrorCode.Interrupted, stored.ErrorCode);
    }
}
