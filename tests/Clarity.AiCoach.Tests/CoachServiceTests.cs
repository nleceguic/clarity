using Clarity.AiCoach;
using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Context;
using Clarity.AiCoach.Guardrails;
using Clarity.AiCoach.Tests.Fakes;
using Xunit;

namespace Clarity.AiCoach.Tests;

public sealed class CoachServiceTests
{
    private static readonly Guid PlayerId = Guid.NewGuid();
    private static readonly Guid PatternId = Guid.NewGuid();

    private static CoachContext SingleModelContext() => new()
    {
        Profile = null,
        Patterns = [new PatternContextItem(PatternId, "GankError", 19, 14, 20, "Increasing", 0.75m, "Doesn't evaluate wave state before committing", null)],
        Strengths = [],
        TrainingGoals = [],
        Match = null,
    };

    private static CoachService BuildService(QueueingAnthropicClient anthropicClient, InMemoryAiCoachInteractionRepository? repository = null) =>
        new(new StubCoachContextBuilder(SingleModelContext()), anthropicClient, repository ?? new InMemoryAiCoachInteractionRepository());

    [Fact]
    public async Task AskAsync_FirstAttemptCitesAValidId_ReturnsAnsweredWithoutFallback()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.Success($"Your ganks are trending up [cite:{PatternId}]."));
        var repository = new InMemoryAiCoachInteractionRepository();
        var service = BuildService(anthropicClient, repository);

        var result = await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        var answered = Assert.IsType<CoachAnswerResult.Answered>(result);
        Assert.False(answered.GuardrailFallbackUsed);
        Assert.Equal([PatternId], answered.CitedIds);
        Assert.Equal(1, anthropicClient.CallCount);
        Assert.Single(repository.Added);
        Assert.False(repository.Added[0].GuardrailFallbackUsed);
    }

    [Fact]
    public async Task AskAsync_PatternLine_PairsImpactWithItsConfidence()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.Success($"Your ganks are trending up [cite:{PatternId}]."));
        var context = SingleModelContext() with
        {
            Patterns = [new PatternContextItem(PatternId, "GankError", 19, 14, 20, "Increasing", 0.75m, null, null, Confidence: 0.62m)],
        };
        var service = new CoachService(new StubCoachContextBuilder(context), anthropicClient, new InMemoryAiCoachInteractionRepository());

        await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        Assert.Contains("impact=0.75 confidence=0.62", Assert.Single(anthropicClient.UserMessagesReceived));
    }

    [Fact]
    public async Task AskAsync_PatternWithoutStoredConfidence_SaysUnknownInsteadOfInventingOne()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.Success($"Your ganks are trending up [cite:{PatternId}]."));
        var service = BuildService(anthropicClient);

        await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        Assert.Contains("impact=0.75 confidence=unknown", Assert.Single(anthropicClient.UserMessagesReceived));
    }

    [Fact]
    public async Task AskAsync_FirstAttemptUncited_RetriesWithStrictPromptAndSucceeds()
    {
        var anthropicClient = new QueueingAnthropicClient(
            new AnthropicResult.Success("Your ganks are trending up with no citation at all here."),
            new AnthropicResult.Success($"Your ganks are trending up [cite:{PatternId}]."));
        var service = BuildService(anthropicClient);

        var result = await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        var answered = Assert.IsType<CoachAnswerResult.Answered>(result);
        Assert.False(answered.GuardrailFallbackUsed);
        Assert.Equal(2, anthropicClient.CallCount);
        Assert.Equal(2, anthropicClient.SystemPromptsReceived.Count);
        Assert.DoesNotContain("REJECTED", anthropicClient.SystemPromptsReceived[0]);
        Assert.Contains("REJECTED", anthropicClient.SystemPromptsReceived[1]);
    }

    [Fact]
    public async Task AskAsync_BothAttemptsFailGuardrail_ReturnsTheFixedFallbackAnswer()
    {
        var anthropicClient = new QueueingAnthropicClient(
            new AnthropicResult.Success("This is an uncited claim about your performance."),
            new AnthropicResult.Success("This is also an uncited claim about your performance."));
        var repository = new InMemoryAiCoachInteractionRepository();
        var service = BuildService(anthropicClient, repository);

        var result = await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        var answered = Assert.IsType<CoachAnswerResult.Answered>(result);
        Assert.True(answered.GuardrailFallbackUsed);
        Assert.Equal(SystemPromptTemplates.CannotDetermineSentence, answered.Response);
        Assert.Empty(answered.CitedIds);
        Assert.Equal(2, anthropicClient.CallCount);
        Assert.Single(repository.Added);
        Assert.True(repository.Added[0].GuardrailFallbackUsed);
    }

    [Fact]
    public async Task AskAsync_ProviderUnavailableOnFirstCall_ReturnsProviderUnavailable_NeverRetriesAndNeverRecordsAnInteraction()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.Unavailable("upstream 500"));
        var repository = new InMemoryAiCoachInteractionRepository();
        var service = BuildService(anthropicClient, repository);

        var result = await service.AskAsync(PlayerId, "Why did I lose match X?", null);

        var unavailable = Assert.IsType<CoachAnswerResult.ProviderUnavailable>(result);
        Assert.Equal("upstream 500", unavailable.Reason);
        Assert.Equal(1, anthropicClient.CallCount);
        Assert.Empty(repository.Added);
    }

    [Fact]
    public async Task AskAsync_RateLimited_ReturnsProviderUnavailable()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.RateLimited(TimeSpan.FromSeconds(5)));
        var service = BuildService(anthropicClient);

        var result = await service.AskAsync(PlayerId, "Why did I lose match X?", null);

        var unavailable = Assert.IsType<CoachAnswerResult.ProviderUnavailable>(result);
        Assert.Contains("5", unavailable.Reason);
    }

    [Fact]
    public async Task AskAsync_HallucinatedCitationOnBothAttempts_ReturnsFallback_NeverSurfacesTheHallucinatedText()
    {
        var fabricatedId = Guid.NewGuid();
        var anthropicClient = new QueueingAnthropicClient(
            new AnthropicResult.Success($"Fabricated claim [cite:{fabricatedId}]."),
            new AnthropicResult.Success($"Still fabricated [cite:{fabricatedId}]."));
        var service = BuildService(anthropicClient);

        var result = await service.AskAsync(PlayerId, "What am I doing repeatedly?", null);

        var answered = Assert.IsType<CoachAnswerResult.Answered>(result);
        Assert.True(answered.GuardrailFallbackUsed);
        Assert.DoesNotContain(fabricatedId.ToString(), answered.Response);
    }
}
