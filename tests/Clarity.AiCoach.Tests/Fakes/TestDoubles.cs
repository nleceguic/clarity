using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Context;
using Clarity.Domain.Entities;
using Clarity.Persistence.Repositories;

namespace Clarity.AiCoach.Tests.Fakes;

internal sealed class StubCoachContextBuilder(CoachContext context) : ICoachContextBuilder
{
    public Guid? LastPlayerId { get; private set; }
    public Guid? LastMatchId { get; private set; }

    public Task<CoachContext> BuildAsync(Guid playerId, Guid? matchId, CancellationToken cancellationToken = default)
    {
        LastPlayerId = playerId;
        LastMatchId = matchId;
        return Task.FromResult(context);
    }
}

internal sealed class QueueingAnthropicClient(params AnthropicResult[] responses) : IAnthropicClient
{
    private readonly Queue<AnthropicResult> _responses = new(responses);

    public List<string> SystemPromptsReceived { get; } = [];

    public List<string> UserMessagesReceived { get; } = [];

    public int CallCount { get; private set; }

    public Task<AnthropicResult> SendMessageAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default)
    {
        CallCount++;
        SystemPromptsReceived.Add(systemPrompt);
        UserMessagesReceived.Add(userMessage);
        return Task.FromResult(_responses.Dequeue());
    }
}

internal sealed class InMemoryAiCoachInteractionRepository : IAiCoachInteractionRepository
{
    public List<AiCoachInteraction> Added { get; } = [];

    public Task<List<AiCoachInteraction>> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Added.Where(a => a.PlayerId == playerId).ToList());

    public Task AddAsync(AiCoachInteraction interaction, CancellationToken cancellationToken = default)
    {
        Added.Add(interaction);
        return Task.CompletedTask;
    }
}
