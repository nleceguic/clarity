using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Domain.ValueObjects;
using Xunit;

namespace Clarity.Domain.Tests.Knowledge;

public sealed class KnowledgeSnapshotBuilderTests
{
    private const int DecisionTimestamp = 1_218_000;
    private static readonly Guid ParticipantId = Guid.NewGuid();
    private static readonly EngineVersion V1 = new(1, 0, 0);

    private static PlayerKnowledgeState Row(
        string subject, KnowledgeState state, string? valueJson, int timestampMs = DecisionTimestamp,
        InformationSource source = InformationSource.Vision, decimal confidence = 1.0m, EngineVersion? engineVersion = null) => new()
        {
            Id = Guid.NewGuid(),
            ParticipantId = ParticipantId,
            TimestampMs = timestampMs,
            Subject = subject,
            State = state,
            ValueJson = valueJson,
            Confidence = new Confidence(confidence),
            Source = source,
            EngineVersion = engineVersion ?? V1,
        };

    private static PlayerKnowledgeState JunglerLastKnown(int timestampMs = DecisionTimestamp) => Row(
        KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.LastKnown,
        """{"region":"TOP_LANE","lastSeenTimestamp":1200000,"secondsAgo":18}""", timestampMs);

    private static PlayerKnowledgeState JunglerUnknown() => Row(
        KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.Unknown,
        """{"region":null,"lastSeenTimestamp":null,"secondsAgo":null}""");

    private static PlayerKnowledgeState SpellUnknown(string spell) => Row(
        KnowledgeSubjects.EnemyJunglerSpell(spell), KnowledgeState.Unknown, $$"""{"spell":"{{spell}}","secondsUntilReady":null}""");

    private static PlayerKnowledgeState WardUnknown() => Row(
        KnowledgeSubjects.EnemyWardNearby, KnowledgeState.Unknown, """{"nearbyWardCount":1}""");

    [Fact]
    public void Build_NoRowsAtTimestamp_IsExplicitlyUnavailable()
    {
        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, []);

        Assert.False(snapshot.IsAvailable);
        Assert.Equal(KnowledgeSnapshot.NoKnowledgeStatesPersisted, snapshot.UnavailableReason);
        Assert.Null(snapshot.EnemyJungler);
        Assert.Empty(snapshot.EnemySummonerSpells);
        Assert.Empty(snapshot.Observations);
    }

    [Fact]
    public void Build_OnlyRowsFromAnEarlierFrame_DoesNotCarryThemForward()
    {
        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [JunglerLastKnown(timestampMs: 1_200_000)]);

        Assert.False(snapshot.IsAvailable);
    }

    [Fact]
    public void Build_LastKnownJungler_MapsLastSeenDetails()
    {
        var jungler = JunglerLastKnown();

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [jungler]);

        Assert.True(snapshot.IsAvailable);
        Assert.Null(snapshot.UnavailableReason);
        var enemyJungler = Assert.IsType<JunglerKnowledge>(snapshot.EnemyJungler);
        Assert.Equal(jungler.Id, enemyJungler.ObservationId);
        Assert.Equal(KnowledgeState.LastKnown, enemyJungler.State);
        Assert.Equal(InformationSource.Vision, enemyJungler.Source);
        Assert.Equal(1.0m, enemyJungler.Confidence?.Value);
        Assert.Equal(1_200_000, enemyJungler.LastSeenTimestampMs);
        Assert.Equal("TOP_LANE", enemyJungler.LastSeenRegion);
        Assert.Equal(18, enemyJungler.SecondsSinceLastSeen);
    }

    [Fact]
    public void Build_UnknownJunglerRow_KeepsUnknownWithItsConfidenceAndNoLastSeen()
    {
        var jungler = JunglerUnknown();

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [jungler]);

        var enemyJungler = Assert.IsType<JunglerKnowledge>(snapshot.EnemyJungler);
        Assert.Equal(jungler.Id, enemyJungler.ObservationId);
        Assert.Equal(KnowledgeState.Unknown, enemyJungler.State);
        Assert.Equal(1.0m, enemyJungler.Confidence?.Value);
        Assert.Null(enemyJungler.LastSeenTimestampMs);
        Assert.Null(enemyJungler.LastSeenRegion);
        Assert.Null(enemyJungler.SecondsSinceLastSeen);
    }

    [Fact]
    public void Build_RowsButNoJunglerRow_ReportsJunglerAsExplicitUnknownWithoutCitation()
    {
        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [WardUnknown()]);

        Assert.True(snapshot.IsAvailable);
        var enemyJungler = Assert.IsType<JunglerKnowledge>(snapshot.EnemyJungler);
        Assert.Equal(KnowledgeState.Unknown, enemyJungler.State);
        Assert.Null(enemyJungler.ObservationId);
        Assert.Null(enemyJungler.Source);
        Assert.Null(enemyJungler.Confidence);
    }

    [Fact]
    public void Build_Spells_MapStateAndCooldownWithFlashFirst()
    {
        var smite = SpellUnknown("Smite");
        var flash = SpellUnknown("Flash");
        var inferredIgnite = Row(
            KnowledgeSubjects.EnemyJunglerSpell("Ignite"), KnowledgeState.Inferred, """{"spell":"Ignite","secondsUntilReady":42}""",
            source: InformationSource.Inference, confidence: 0.6m);

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [smite, inferredIgnite, flash]);

        Assert.Equal(["Flash", "Ignite", "Smite"], snapshot.EnemySummonerSpells.Select(s => s.Spell));
        var flashKnowledge = snapshot.EnemySummonerSpells[0];
        Assert.Equal(flash.Id, flashKnowledge.ObservationId);
        Assert.Equal(KnowledgeState.Unknown, flashKnowledge.State);
        Assert.Null(flashKnowledge.SecondsUntilReady);
        var ignite = snapshot.EnemySummonerSpells[1];
        Assert.Equal(KnowledgeState.Inferred, ignite.State);
        Assert.Equal(InformationSource.Inference, ignite.Source);
        Assert.Equal(0.6m, ignite.Confidence.Value);
        Assert.Equal(42, ignite.SecondsUntilReady);
    }

    [Fact]
    public void Build_Observations_AreRankedByRelevanceAndCappedAtFive()
    {
        var rows = new[]
        {
            SpellUnknown("Smite"), WardUnknown(), SpellUnknown("Flash"), JunglerLastKnown(),
            SpellUnknown("Ignite"), SpellUnknown("Exhaust"),
        };

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, rows);

        Assert.Equal(KnowledgeSnapshotBuilder.MaxObservations, snapshot.Observations.Count);
        Assert.Equal(
            [
                KnowledgeSubjects.EnemyJunglerPosition,
                KnowledgeSubjects.EnemyWardNearby,
                "ENEMY_JUNGLER_FLASH",
                "ENEMY_JUNGLER_EXHAUST",
                "ENEMY_JUNGLER_IGNITE",
            ],
            snapshot.Observations.Select(o => o.Subject));
        Assert.All(snapshot.Observations, o => Assert.Contains(rows, r => r.Id == o.Id && r.State == o.State && r.Source == o.Source));
    }

    [Fact]
    public void Build_DuplicateSubjectFromReanalysis_KeepsNewestEngineVersion()
    {
        var older = JunglerLastKnown();
        var newer = Row(KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.Unknown, null, engineVersion: new EngineVersion(1, 1, 0));

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [older, newer]);

        Assert.Equal(newer.Id, snapshot.EnemyJungler?.ObservationId);
        Assert.Single(snapshot.Observations);
    }

    [Fact]
    public void Build_MalformedValueJson_LeavesDetailsNullInsteadOfThrowing()
    {
        var row = Row(KnowledgeSubjects.EnemyJunglerPosition, KnowledgeState.LastKnown, "not json");

        var snapshot = KnowledgeSnapshotBuilder.Build(DecisionTimestamp, [row]);

        Assert.Equal(KnowledgeState.LastKnown, snapshot.EnemyJungler?.State);
        Assert.Null(snapshot.EnemyJungler?.LastSeenRegion);
    }
}
