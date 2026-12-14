using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Api.IntegrationTests;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;
using Clarity.Domain.Knowledge;
using Clarity.Domain.ValueObjects;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clarity.Worker.IntegrationTests.Jobs;

/// <summary>
/// Simulates matches analyzed before knowledge was persisted at decision timestamps: decision points
/// exist, but no knowledge row at their exact timestamps. The backfill must add only those rows.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class DecisionKnowledgeBackfillJobTests(PostgresFixture fixture)
{
    private const string FixturePuuid = "puuid-d1";

    // Two of the fixture's real decision timestamps; neither is a minute boundary.
    private static readonly int[] DecisionTimestamps = [725000, 785000];

    private static string LoadFixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Decisions", name));

    private static DecisionKnowledgeBackfillJob BuildJob(ClarityDbContext dbContext) => new(
        dbContext,
        new PlayerKnowledgeStateRepository(dbContext),
        new GameStateReconstructor(),
        new PlayerKnowledgeEngine(),
        NullLogger<DecisionKnowledgeBackfillJob>.Instance);

    private async Task<Participant> SeedLegacyMatchAsync(bool withRawJson)
    {
        var puuid = $"backfill-{Guid.CreateVersion7()}";
        var player = new Player { Id = Guid.CreateVersion7(), DisplayName = "Backfill Test", Email = $"backfill-{Guid.NewGuid()}@test.clarity.dev", PasswordHash = "test-hash", CreatedAtUtc = DateTimeOffset.UtcNow };
        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            PlayerId = player.Id,
            Puuid = puuid,
            RiotGameName = "Backfill Test",
            RiotTagLine = "NA1",
            Region = "na1",
            IsVerified = true,
            LinkedAtUtc = DateTimeOffset.UtcNow,
            SummonerLevel = 100,
        };
        var match = new Match
        {
            Id = Guid.CreateVersion7(),
            RiotMatchId = $"NA1_{Guid.CreateVersion7()}",
            GameVersion = "14.23.601.1234",
            QueueId = 420,
            GameStartUtc = DateTimeOffset.UtcNow,
            DurationSeconds = 1800,
        };
        var participant = new Participant
        {
            Id = Guid.CreateVersion7(),
            MatchId = match.Id,
            AccountId = account.Id,
            Puuid = puuid,
            ChampionId = 64,
            ChampionName = "Lee Sin",
            TeamId = 100,
            Role = Role.Jungle,
            Win = true,
        };

        await using var dbContext = fixture.CreateDbContext();
        dbContext.Players.Add(player);
        dbContext.Accounts.Add(account);
        dbContext.Matches.Add(match);
        if (withRawJson)
        {
            dbContext.Entry(match).Property("RawMatchJson").CurrentValue = LoadFixture("match.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal);
            dbContext.Entry(match).Property("RawTimelineJson").CurrentValue = LoadFixture("timeline.json").Replace(FixturePuuid, puuid, StringComparison.Ordinal);
        }

        dbContext.Participants.Add(participant);
        foreach (var timestamp in DecisionTimestamps)
        {
            dbContext.DecisionPoints.Add(new DecisionPoint
            {
                Id = Guid.CreateVersion7(),
                ParticipantId = participant.Id,
                TimestampMs = timestamp,
                Type = DecisionPointType.Recall,
                ObservableScore = new Confidence(0.6m),
                TrueStateScore = new Confidence(0.45m),
                Quality = new DecisionQuality(DecisionQualityLevel.Neutral, new Confidence(0.5m)),
                Confidence = new Confidence(0.5m),
                EngineVersion = new EngineVersion(1, 0, 0),
            });
        }

        // What the old pipeline left behind: knowledge at a frame boundary only.
        dbContext.PlayerKnowledgeStates.Add(new PlayerKnowledgeState
        {
            Id = Guid.CreateVersion7(),
            ParticipantId = participant.Id,
            TimestampMs = 720000,
            Subject = KnowledgeSubjects.EnemyJunglerPosition,
            State = KnowledgeState.Unknown,
            ValueJson = null,
            Confidence = new Confidence(1.0m),
            Source = InformationSource.Vision,
            EngineVersion = new EngineVersion(1, 0, 0),
        });

        await dbContext.SaveChangesAsync();
        return participant;
    }

    [Fact]
    public async Task RunAsync_LegacyMatch_AddsKnowledgeAtDecisionTimestampsOnly()
    {
        var participant = await SeedLegacyMatchAsync(withRawJson: true);

        await using (var dbContext = fixture.CreateDbContext())
        {
            var result = await BuildJob(dbContext).RunAsync(CancellationToken.None);
            Assert.True(result.MatchesBackfilled >= 1);
        }

        await using var readContext = fixture.CreateDbContext();
        var rows = await readContext.PlayerKnowledgeStates.Where(k => k.ParticipantId == participant.Id).ToListAsync();
        Assert.Equal([720000, .. DecisionTimestamps], rows.Select(r => r.TimestampMs).Distinct().Order());
        Assert.Equal(2, await readContext.DecisionPoints.CountAsync(d => d.ParticipantId == participant.Id));

        foreach (var timestamp in DecisionTimestamps)
        {
            var snapshot = KnowledgeSnapshotBuilder.Build(timestamp, rows);
            Assert.True(snapshot.IsAvailable);
            Assert.NotNull(snapshot.EnemyJungler?.ObservationId);
            Assert.Equal(["Flash", "Smite"], snapshot.EnemySummonerSpells.Select(s => s.Spell));
        }
    }

    [Fact]
    public async Task RunAsync_SecondRun_InsertsNothingForAnAlreadyBackfilledMatch()
    {
        var participant = await SeedLegacyMatchAsync(withRawJson: true);

        await using (var first = fixture.CreateDbContext())
        {
            await BuildJob(first).RunAsync(CancellationToken.None);
        }

        int CountRows(ClarityDbContext db) => db.PlayerKnowledgeStates.Count(k => k.ParticipantId == participant.Id);
        int afterFirst;
        await using (var readContext = fixture.CreateDbContext())
        {
            afterFirst = CountRows(readContext);
        }

        await using (var second = fixture.CreateDbContext())
        {
            await BuildJob(second).RunAsync(CancellationToken.None);
        }

        await using var finalContext = fixture.CreateDbContext();
        Assert.Equal(afterFirst, CountRows(finalContext));
        Assert.DoesNotContain(
            await new PlayerKnowledgeStateRepository(finalContext).GetDecisionTimestampsWithoutKnowledgeAsync(),
            g => g.ParticipantId == participant.Id);
    }

    [Fact]
    public async Task RunAsync_MatchWithoutRawJson_IsSkippedAndLeftWithoutSnapshot()
    {
        var participant = await SeedLegacyMatchAsync(withRawJson: false);

        KnowledgeBackfillResult result;
        await using (var dbContext = fixture.CreateDbContext())
        {
            result = await BuildJob(dbContext).RunAsync(CancellationToken.None);
        }

        Assert.True(result.MatchesWithoutRawJson >= 1);
        await using var readContext = fixture.CreateDbContext();
        var rows = await readContext.PlayerKnowledgeStates.Where(k => k.ParticipantId == participant.Id).ToListAsync();
        Assert.Equal([720000], rows.Select(r => r.TimestampMs));
        Assert.All(DecisionTimestamps, t => Assert.False(KnowledgeSnapshotBuilder.Build(t, rows).IsAvailable));
    }
}
