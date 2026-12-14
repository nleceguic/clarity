using Clarity.AiCoach.Anthropic;
using Clarity.AiCoach.Context;
using Clarity.AiCoach.Tests.Fakes;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Domain.ValueObjects;
using Xunit;

namespace Clarity.AiCoach.Tests;

public sealed class CoachServiceKnowledgeTests
{
    private static readonly Guid PlayerId = Guid.NewGuid();
    private static readonly Guid MatchId = Guid.NewGuid();
    private static readonly Guid DecisionId = Guid.NewGuid();
    private static readonly Guid JunglerRowId = Guid.NewGuid();
    private static readonly Guid FlashRowId = Guid.NewGuid();
    private static readonly Guid WardRowId = Guid.NewGuid();

    private static readonly KnowledgeSnapshot Snapshot = new(
        1_218_000,
        true,
        null,
        new JunglerKnowledge(JunglerRowId, KnowledgeState.LastKnown, InformationSource.Vision, new Confidence(1.0m), 1_200_000, "TOP_LANE", 18),
        [new SpellKnowledge(FlashRowId, "Flash", KnowledgeState.Unknown, InformationSource.Vision, new Confidence(1.0m), null)],
        [
            new KnowledgeSnapshotObservation(JunglerRowId, KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.LastKnown, InformationSource.Vision, new Confidence(1.0m)),
            new KnowledgeSnapshotObservation(WardRowId, KnowledgeSubjects.EnemyWardNearby, KnowledgeState.Unknown, InformationSource.Vision, new Confidence(1.0m)),
            new KnowledgeSnapshotObservation(FlashRowId, "ENEMY_JUNGLER_FLASH", KnowledgeState.Unknown, InformationSource.Vision, new Confidence(1.0m)),
        ]);

    private static CoachContext ContextWith(KnowledgeSnapshot? knowledge) => new()
    {
        Profile = null,
        Patterns = [],
        Strengths = [],
        TrainingGoals = [],
        Match = new MatchContext(
            MatchId, false,
            [new DecisionContextItem(DecisionId, "Gank", "Ganked top lane", "Questionable", [], [], knowledge)],
            []),
    };

    [Fact]
    public void AllCitableIds_IncludeEveryKnowledgeRowIdOnce()
    {
        var ids = ContextWith(Snapshot).AllCitableIds;

        Assert.Equal([DecisionId, JunglerRowId, WardRowId, FlashRowId], ids);
    }

    [Fact]
    public void AllCitableIds_JunglerWithoutRow_IsNotCitable()
    {
        var snapshot = Snapshot with
        {
            EnemyJungler = new JunglerKnowledge(null, KnowledgeState.Unknown, null, null, null, null, null),
            EnemySummonerSpells = [],
            Observations = [Snapshot.Observations[1]],
        };

        Assert.Equal([DecisionId, WardRowId], ContextWith(snapshot).AllCitableIds);
    }

    [Fact]
    public async Task AskAsync_MatchScoped_SendsKnowledgeWithIdsAndAcceptsCitationOfIt()
    {
        var anthropicClient = new QueueingAnthropicClient(
            new AnthropicResult.Success($"The enemy jungler was last seen top lane 18s before your gank [cite:{JunglerRowId}]."));
        var service = new CoachService(
            new StubCoachContextBuilder(ContextWith(Snapshot)), anthropicClient, new InMemoryAiCoachInteractionRepository());

        var result = await service.AskAsync(PlayerId, "Why was that gank bad?", MatchId);

        var answered = Assert.IsType<CoachAnswerResult.Answered>(result);
        Assert.False(answered.GuardrailFallbackUsed);
        Assert.Equal([JunglerRowId], answered.CitedIds);

        var message = Assert.Single(anthropicClient.UserMessagesReceived);
        Assert.Contains("Player knowledge at 1218000ms", message);
        Assert.Contains($"id={JunglerRowId} subject=ENEMY_JUNGLER_POSITION state=LastKnown source=Vision confidence=1.00 lastSeenTimestampMs=1200000 lastSeenRegion=TOP_LANE secondsSinceLastSeen=18", message);
        Assert.Contains($"id={FlashRowId} subject=ENEMY_JUNGLER_FLASH spell=Flash state=Unknown source=Vision confidence=1.00 secondsUntilReady=null", message);
        Assert.Contains($"id={WardRowId} subject=ENEMY_WARD_NEARBY state=Unknown", message);
        Assert.Single(message.Split('\n'), l => l.Contains($"id={JunglerRowId}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AskAsync_UnavailableSnapshot_IsStatedExplicitly()
    {
        var anthropicClient = new QueueingAnthropicClient(new AnthropicResult.Success($"That gank was questionable [cite:{DecisionId}]."));
        var service = new CoachService(
            new StubCoachContextBuilder(ContextWith(KnowledgeSnapshot.Unavailable(1_218_000))), anthropicClient, new InMemoryAiCoachInteractionRepository());

        await service.AskAsync(PlayerId, "Why was that gank bad?", MatchId);

        Assert.Contains(
            "Player knowledge at 1218000ms: unavailable (reason=NoKnowledgeStatesPersisted).",
            Assert.Single(anthropicClient.UserMessagesReceived));
    }
}
