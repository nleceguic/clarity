using Clarity.Api.Controllers;
using Clarity.Contracts.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

/// <summary>No Postgres needed — the Duo endpoint is a pure 501 stub (Spec §28b).</summary>
public sealed class DuoControllerTests
{
    private static DuoController BuildController(Guid? callerPlayerId)
    {
        var controller = new DuoController { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        if (callerPlayerId is { } id)
        {
            TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
        }

        return controller;
    }

    [Fact]
    public void GetInsights_WithPlayerIdHeader_Returns501WithPlannedForMetadata()
    {
        var controller = BuildController(Guid.NewGuid());

        var result = controller.GetInsights(Guid.NewGuid());

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status501NotImplemented, objectResult.StatusCode);
        var body = Assert.IsType<NotImplementedResponse>(objectResult.Value);
        Assert.Contains("28b", body.PlannedFor);
    }

    [Fact]
    public void GetInsights_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        var controller = BuildController(null);

        var result = controller.GetInsights(Guid.NewGuid());

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
