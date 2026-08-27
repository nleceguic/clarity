using Clarity.AiCoach;
using Clarity.Api.Controllers;
using Clarity.Api.IntegrationTests.Fakes;
using Clarity.Contracts.Coach;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Clarity.Api.IntegrationTests.Controllers;

/// <summary>No Postgres needed — <see cref="CoachController"/>'s own logic is routing plus mapping <see cref="CoachAnswerResult"/> to an HTTP response, exercised here with a stub <see cref="ICoachService"/>. <see cref="AiCoach.Tests.CoachServiceTests"/> (a separate project) covers the real service's guardrail/retry logic.</summary>
public sealed class CoachControllerTests
{
    private static CoachController BuildController(CoachAnswerResult result, Guid? callerPlayerId)
    {
        var controller = new CoachController(new StubCoachService(result))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };
        if (callerPlayerId is { } id)
        {
            TestAuthentication.SetCallerPlayerId(controller.HttpContext, id);
        }

        return controller;
    }

    [Fact]
    public async Task Ask_ServiceReturnsAnAnsweredResult_ReturnsOkWithTheAnswer()
    {
        var citedId = Guid.NewGuid();
        var answered = new CoachAnswerResult.Answered("You have a recurring gank-timing pattern.", [citedId], GuardrailFallbackUsed: false);
        var controller = BuildController(answered, Guid.NewGuid());

        var result = await controller.Ask(new AskCoachRequest("What am I doing repeatedly?"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<AskCoachResponse>(okResult.Value);
        Assert.Equal("You have a recurring gank-timing pattern.", response.Answer);
        Assert.Equal([citedId], response.CitedIds);
        Assert.False(response.GuardrailFallbackUsed);
    }

    /// <summary>Spec's explicit testing requirement: when the LLM provider call fails/times out, the endpoint returns 503, never a fabricated answer.</summary>
    [Fact]
    public async Task Ask_ServiceReturnsProviderUnavailable_Returns503_NotAFabricatedAnswer()
    {
        var controller = BuildController(new CoachAnswerResult.ProviderUnavailable("Anthropic API timed out."), Guid.NewGuid());

        var result = await controller.Ask(new AskCoachRequest("Why did I lose match X?"), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, objectResult.StatusCode);
    }

    [Fact]
    public async Task Ask_GuardrailFallbackUsed_StillReturnsOkWithTheFixedFallbackSentence()
    {
        var fallback = new CoachAnswerResult.Answered(
            "I don't have enough reliably-cited information to answer that.", [], GuardrailFallbackUsed: true);
        var controller = BuildController(fallback, Guid.NewGuid());

        var result = await controller.Ask(new AskCoachRequest("Did I ping enough?"), CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<AskCoachResponse>(okResult.Value);
        Assert.True(response.GuardrailFallbackUsed);
        Assert.Empty(response.CitedIds);
    }

    [Fact]
    public async Task Ask_EmptyQuestion_ReturnsBadRequest()
    {
        var controller = BuildController(new CoachAnswerResult.Answered("n/a", [], false), Guid.NewGuid());

        var result = await controller.Ask(new AskCoachRequest("   "), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Ask_MissingPlayerIdHeader_ReturnsUnauthorized()
    {
        var controller = BuildController(new CoachAnswerResult.Answered("n/a", [], false), null);

        var result = await controller.Ask(new AskCoachRequest("hi"), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
