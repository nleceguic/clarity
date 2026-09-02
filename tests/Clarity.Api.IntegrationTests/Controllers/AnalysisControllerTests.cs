using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Api.Services;
using Clarity.Contracts.Analysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

/// <summary>
/// No Postgres needed — <see cref="AnalysisController"/>'s own logic is routing plus
/// <see cref="IAnalysisRunStore"/> lookups, both exercised here with the real in-memory store and a
/// stub runner. <see cref="Services.PlayerAnalysisRunnerTests"/> covers the runner's own real logic
/// against a real database.
/// </summary>
public sealed class AnalysisControllerTests
{
    private static AnalysisController BuildController(AnalysisRunResponse runnerResponse, IAnalysisRunStore store, Guid? callerPlayerId)
    {
        var controller = new AnalysisController(new StubPlayerAnalysisRunner(runnerResponse), new StubPlayerProfileCalculator(), new StubChampionRecommendationCalculator(), store)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        if (callerPlayerId is { } id)
        {
            TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
        }

        return controller;
    }

    private static AnalysisRunResponse CompletedResponse() =>
        new(Guid.NewGuid(), "Completed", true, null, 3, 1, 1, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Run_DelegatesToRunnerAndReturnsItsResponse()
    {
        var playerId = Guid.NewGuid();
        var response = CompletedResponse();
        var controller = BuildController(response, new InMemoryAnalysisRunStore(), playerId);

        var result = await controller.Run(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Same(response, okResult.Value);
    }

    [Fact]
    public async Task Run_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        var controller = BuildController(CompletedResponse(), new InMemoryAnalysisRunStore(), null);

        var result = await controller.Run(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public void Get_UnknownRunId_ReturnsNotFound()
    {
        var controller = BuildController(CompletedResponse(), new InMemoryAnalysisRunStore(), Guid.NewGuid());

        var result = controller.Get(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public void Get_RunBelongsToDifferentPlayer_ReturnsForbidden()
    {
        var store = new InMemoryAnalysisRunStore();
        var runId = Guid.NewGuid();
        var ownerPlayerId = Guid.NewGuid();
        store.Save(new AnalysisRunRecord(runId, ownerPlayerId, CompletedResponse()));

        var controller = BuildController(CompletedResponse(), store, Guid.NewGuid());

        var result = controller.Get(runId);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
    }

    [Fact]
    public void Get_OwnRun_ReturnsItsResponse()
    {
        var store = new InMemoryAnalysisRunStore();
        var runId = Guid.NewGuid();
        var playerId = Guid.NewGuid();
        var response = CompletedResponse();
        store.Save(new AnalysisRunRecord(runId, playerId, response));

        var controller = BuildController(CompletedResponse(), store, playerId);

        var result = controller.Get(runId);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Same(response, okResult.Value);
    }
}
