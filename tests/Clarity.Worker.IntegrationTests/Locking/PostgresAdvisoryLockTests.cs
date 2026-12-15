using Clarity.Api.IntegrationTests;
using Clarity.Persistence.Locking;

namespace Clarity.Worker.IntegrationTests.Locking;

[Collection(PostgresCollection.Name)]
public sealed class PostgresAdvisoryLockTests(PostgresFixture fixture)
{
    [Fact]
    public async Task AcquireAsync_KeyHeldByAnotherSession_WaitsUntilItIsReleased()
    {
        var key = AdvisoryLockKeys.PlayerAggregates(Guid.CreateVersion7());
        await using var first = fixture.CreateDbContext();
        await using var second = fixture.CreateDbContext();

        var held = await new PostgresAdvisoryLock(first).AcquireAsync(key);
        var waiting = new PostgresAdvisoryLock(second).AcquireAsync(key);

        await Task.Delay(300);
        Assert.False(waiting.IsCompleted);

        await held.DisposeAsync();
        await using var acquired = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task AcquireAsync_DifferentKeys_DoNotBlockEachOther()
    {
        await using var first = fixture.CreateDbContext();
        await using var second = fixture.CreateDbContext();

        await using var a = await new PostgresAdvisoryLock(first).AcquireAsync(AdvisoryLockKeys.MatchAnalysis(Guid.CreateVersion7()));
        await using var b = await new PostgresAdvisoryLock(second).AcquireAsync(AdvisoryLockKeys.MatchAnalysis(Guid.CreateVersion7()))
            .WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task AcquireAsync_SameDbContextTwice_IsReentrant()
    {
        var key = AdvisoryLockKeys.PlayerAggregates(Guid.CreateVersion7());
        await using var dbContext = fixture.CreateDbContext();
        var advisoryLock = new PostgresAdvisoryLock(dbContext);

        await using var outer = await advisoryLock.AcquireAsync(key);
        await using var inner = await advisoryLock.AcquireAsync(key).WaitAsync(TimeSpan.FromSeconds(10));
    }
}
