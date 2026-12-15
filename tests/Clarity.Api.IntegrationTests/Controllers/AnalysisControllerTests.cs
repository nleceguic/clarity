using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Contracts.Analysis;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

[Collection(PostgresCollection.Name)]
public sealed class AnalysisControllerTests(PostgresFixture fixture)
{
    private static AnalysisController BuildController(
        Persistence.ClarityDbContext dbContext, Guid? callerPlayerId, RecordingBackgroundJobClient? jobs = null, string? locale = null)
    {
        var repository = new AnalysisRunRepository(dbContext);
        var scheduler = new AnalysisRunScheduler(
            repository, jobs ?? new RecordingBackgroundJobClient(), TimeProvider.System, NullLogger<AnalysisRunScheduler>.Instance);
        var controller = new AnalysisController(scheduler, repository)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        if (callerPlayerId is { } id)
        {
            TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
        }

        if (locale is not null)
        {
            controller.HttpContext.Request.Headers["X-Locale"] = locale;
        }

        return controller;
    }

    private async Task<Guid> CreatePlayerAsync()
    {
        await using var dbContext = fixture.CreateDbContext();
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Analysis Controller Test", Email = $"analysis-ctrl-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        dbContext.Players.Add(player);
        await dbContext.SaveChangesAsync();
        return player.Id;
    }

    private async Task<AnalysisRun> SeedRunAsync(Guid playerId, Action<AnalysisRun>? configure = null)
    {
        var now = DateTimeOffset.UtcNow;
        var run = new AnalysisRun
        {
            Id = Guid.CreateVersion7(),
            PlayerId = playerId,
            Kind = AnalysisRunKind.Recompute,
            RequestedMatchCount = 0,
            Status = AnalysisRunStatus.Queued,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        await using var dbContext = fixture.CreateDbContext();
        var repository = new AnalysisRunRepository(dbContext);
        await repository.TryAddAsync(run);
        if (configure is not null)
        {
            configure(run);
            await repository.SaveProgressAsync(run);
        }

        return run;
    }

    [Fact]
    public async Task Get_OwnRun_ReturnsItsPersistedState()
    {
        var playerId = await CreatePlayerAsync();
        var run = await SeedRunAsync(playerId, r =>
        {
            r.Status = AnalysisRunStatus.Analyzing;
            r.CurrentStep = AnalysisRunStep.AnalyzingMatches;
            r.MatchesToAnalyze = 5;
            r.MatchesAnalyzed = 2;
        });
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, playerId).Get(run.Id, CancellationToken.None);

        var response = Assert.IsType<AnalysisRunResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(("Analyzing", "AnalyzingMatches", 5, 2), (response.Status, response.CurrentStep, response.MatchesToAnalyze, response.MatchesAnalyzed));
        Assert.Null(response.ErrorSummary);
    }

    [Fact]
    public async Task Get_AnotherPlayersRun_ReturnsForbidden()
    {
        var ownerId = await CreatePlayerAsync();
        var otherId = await CreatePlayerAsync();
        var run = await SeedRunAsync(ownerId);
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, otherId).Get(run.Id, CancellationToken.None);

        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Get_UnknownRun_ReturnsNotFound()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, playerId).Get(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task Get_MissingCaller_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, callerPlayerId: null).Get(Guid.CreateVersion7(), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Get_PartiallyCompletedRun_ListsFailuresWithALocalizedSummary()
    {
        var playerId = await CreatePlayerAsync();
        var run = await SeedRunAsync(playerId, r =>
        {
            r.Status = AnalysisRunStatus.PartiallyCompleted;
            r.MatchesFailed = 1;
            r.Failures = [new(AnalysisRunFailureStage.FetchMatch, "EUW1_42")];
        });
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, playerId, locale: "es").Get(run.Id, CancellationToken.None);

        var response = Assert.IsType<AnalysisRunResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(new AnalysisRunFailureResponse("FetchMatch", "EUW1_42"), Assert.Single(response.Failures));
        Assert.Null(response.ErrorCode);
        Assert.StartsWith("1 partida(s) no se pudieron procesar", response.ErrorSummary);
    }

    [Fact]
    public async Task Get_FailedRun_ReturnsItsErrorCodeAndSummary()
    {
        var playerId = await CreatePlayerAsync();
        var run = await SeedRunAsync(playerId, r =>
        {
            r.Status = AnalysisRunStatus.Failed;
            r.ErrorCode = AnalysisRunErrorCode.RiotApiUnavailable;
        });
        await using var dbContext = fixture.CreateDbContext();

        var result = await BuildController(dbContext, playerId).Get(run.Id, CancellationToken.None);

        var response = Assert.IsType<AnalysisRunResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("RiotApiUnavailable", response.ErrorCode);
        Assert.Equal("We couldn't get your matches from Riot. Please try again in a few minutes.", response.ErrorSummary);
    }

    [Fact]
    public async Task Run_StartsARecomputeRun_AndReturnsTheActiveOneOnASecondRequest()
    {
        var playerId = await CreatePlayerAsync();
        await using var dbContext = fixture.CreateDbContext();
        var jobs = new RecordingBackgroundJobClient();
        var controller = BuildController(dbContext, playerId, jobs);

        var first = Assert.IsType<AcceptedResult>(await controller.Run(CancellationToken.None));
        var second = Assert.IsType<AcceptedResult>(await controller.Run(CancellationToken.None));

        var firstRun = Assert.IsType<AnalysisRunResponse>(first.Value);
        Assert.Equal(("Recompute", "Queued", (Guid?)null), (firstRun.Kind, firstRun.Status, firstRun.AccountId));
        Assert.Equal($"/api/v1/analysis/{firstRun.RunId}", first.Location);
        Assert.Equal(firstRun.RunId, ((AnalysisRunResponse)second.Value!).RunId);
        Assert.Equal([firstRun.RunId], jobs.EnqueuedRunIds);
    }

    [Fact]
    public async Task Run_MissingCaller_ReturnsUnauthorized()
    {
        await using var dbContext = fixture.CreateDbContext();

        Assert.IsType<UnauthorizedObjectResult>(await BuildController(dbContext, callerPlayerId: null).Run(CancellationToken.None));
    }
}
