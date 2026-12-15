using Clarity.Analysis.Decisions;
using Clarity.Analysis.Knowledge;
using Clarity.Api.IntegrationTests;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Worker.IntegrationTests.Analysis;

/// <summary>
/// A participant analyzed by an older engine version: its rows stay, the match is pending again, the
/// pipeline stores the current version's rows next to them, and every read serves only the current ones.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class VersionedReanalysisTests(PostgresFixture fixture)
{
    private static readonly EngineVersion OldVersion = new(1, 0, 0);
    private const int OldDecisionTimestampMs = 123_000;

    private async Task SeedOldVersionRowsAsync(Guid participantId, int knowledgeTimestampMs)
    {
        await using var db = fixture.CreateDbContext();
        var decisionPointId = Guid.CreateVersion7();
        await new DecisionPointRepository(db).AddAggregateAsync(
            new DecisionPoint
            {
                Id = decisionPointId,
                ParticipantId = participantId,
                TimestampMs = OldDecisionTimestampMs,
                Type = DecisionPointType.Gank,
                ObservableScore = new Confidence(0.40m),
                TrueStateScore = new Confidence(0.20m),
                Quality = new DecisionQuality(DecisionQualityLevel.Questionable, new Confidence(0.70m)),
                Confidence = new Confidence(0.70m),
                EngineVersion = OldVersion,
            },
            new Decision { Id = Guid.CreateVersion7(), DecisionPointId = decisionPointId, ActionDescription = "old", ActionTimestampMs = OldDecisionTimestampMs },
            [],
            [new Error
            {
                Id = Guid.CreateVersion7(),
                DecisionPointId = decisionPointId,
                TaxonomyCode = ErrorTaxonomyCode.ObjectiveError,
                Severity = "High",
                EvidenceEventIds = [],
                ProbableCause = "old engine",
                Confidence = new Confidence(0.70m),
                EngineVersion = OldVersion,
            }],
            []);

        db.PlayerKnowledgeStates.Add(new PlayerKnowledgeState
        {
            Id = Guid.CreateVersion7(),
            ParticipantId = participantId,
            TimestampMs = knowledgeTimestampMs,
            Subject = PlayerKnowledgeEngine.EnemyJunglerPositionSubject,
            State = KnowledgeState.LastKnown,
            ValueJson = """{"region":"RIVER","lastSeenTimestamp":60000,"secondsAgo":60}""",
            Confidence = new Confidence(0.80m),
            Source = InformationSource.Vision,
            EngineVersion = OldVersion,
        });
        await db.SaveChangesAsync();
    }

    private async Task<bool> IsPendingAsync(Guid matchId)
    {
        await using var db = fixture.CreateDbContext();
        return (await new MatchRepository(db).GetIdsWithUnanalyzedParticipantsAsync(CurrentAnalysisVersions.Value)).Contains(matchId);
    }

    private async Task AnalyzeAsync(Guid matchId)
    {
        await using var db = fixture.CreateDbContext();
        Assert.True(await WorkerTestServices.Orchestrator(db).ReconstructAndPersistAsync(matchId));
    }

    [Fact]
    public async Task OlderEngineVersion_IsReanalyzedNextToItsRows_AndReadsServeOnlyTheCurrentVersion()
    {
        var (player, match, participant) = await FixtureMatchSeeder.SeedAsync(fixture);

        // Find a timestamp the current engine will also write, so both versions have a row there.
        await AnalyzeAsync(match.Id);
        int sharedTimestampMs;
        await using (var db = fixture.CreateDbContext())
        {
            sharedTimestampMs = (await db.DecisionPoints.Where(d => d.ParticipantId == participant.Id).Select(d => d.TimestampMs).ToListAsync()).Min();
            db.ParticipantAnalyses.RemoveRange(db.ParticipantAnalyses.Where(a => a.ParticipantId == participant.Id));
            db.DecisionPoints.RemoveRange(db.DecisionPoints.Where(d => d.ParticipantId == participant.Id));
            db.PlayerKnowledgeStates.RemoveRange(db.PlayerKnowledgeStates.Where(k => k.ParticipantId == participant.Id));
            await db.SaveChangesAsync();
        }

        await SeedOldVersionRowsAsync(participant.Id, sharedTimestampMs);
        Assert.True(await IsPendingAsync(match.Id));

        await AnalyzeAsync(match.Id);

        Assert.False(await IsPendingAsync(match.Id));
        await using (var db = fixture.CreateDbContext())
        {
            var stored = await db.DecisionPoints.Where(d => d.ParticipantId == participant.Id).ToListAsync();
            Assert.Single(stored, d => d.EngineVersion == OldVersion); // immutable: the old row stays
            Assert.Equal(5, stored.Count(d => d.EngineVersion == DecisionPointDetector.CurrentEngineVersion));

            var aggregates = await new DecisionPointRepository(db).GetAggregatesByParticipantIdAsync(participant.Id);
            Assert.Equal(5, aggregates.Count);
            Assert.All(aggregates, a => Assert.Equal(DecisionPointDetector.CurrentEngineVersion, a.DecisionPoint.EngineVersion));

            var errors = await new PatternRepository(db).GetErrorRecordsForPlayerAsync(player.Id);
            Assert.DoesNotContain(errors, e => e.TaxonomyCode == ErrorTaxonomyCode.ObjectiveError && e.Severity == "High" && e.Confidence.Value == 0.70m);

            var knowledge = await new PlayerKnowledgeStateRepository(db).GetByParticipantAtTimestampsAsync(participant.Id, [sharedTimestampMs]);
            Assert.NotEmpty(knowledge);
            Assert.All(knowledge, k => Assert.Equal(PlayerKnowledgeEngine.CurrentEngineVersion, k.EngineVersion));
        }

        await AnalyzeAsync(match.Id);
        await using (var db = fixture.CreateDbContext())
        {
            Assert.Equal(6, await db.DecisionPoints.CountAsync(d => d.ParticipantId == participant.Id));
        }
    }
}
