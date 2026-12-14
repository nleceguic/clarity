using Clarity.Analysis.GameState;
using Clarity.Analysis.Knowledge;
using Clarity.Domain.Entities;
using Clarity.Persistence;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Jobs;

public sealed record KnowledgeBackfillResult(
    int TimestampsMissing, int MatchesBackfilled, int RowsInserted, int MatchesWithoutRawJson, int MatchesFailed);

/// <summary>
/// One-off backfill for matches analyzed before knowledge was persisted at decision timestamps: for
/// every decision point with no knowledge row at its exact timestamp, re-derives knowledge at that
/// timestamp and inserts only knowledge rows. Decision points, errors and strengths are never touched,
/// so unlike re-running analysis it creates no duplicates. Idempotent: a second run finds no gaps.
///
/// Knowledge is derived from the match's raw JSON through the same reconstructor the pipeline uses; a
/// match without raw JSON is skipped and its decisions keep an unavailable snapshot rather than
/// anything approximated.
/// </summary>
public sealed class DecisionKnowledgeBackfillJob(
    ClarityDbContext dbContext,
    IPlayerKnowledgeStateRepository knowledgeStateRepository,
    IGameStateReconstructor reconstructor,
    IPlayerKnowledgeEngine knowledgeEngine,
    ILogger<DecisionKnowledgeBackfillJob> logger)
{
    public async Task<KnowledgeBackfillResult> RunAsync(CancellationToken cancellationToken)
    {
        var gaps = await knowledgeStateRepository.GetDecisionTimestampsWithoutKnowledgeAsync(cancellationToken);
        var matchesBackfilled = 0;
        var rowsInserted = 0;
        var matchesWithoutRawJson = 0;
        var matchesFailed = 0;

        foreach (var matchGaps in gaps.GroupBy(g => g.MatchId))
        {
            var raw = await dbContext.Matches
                .Where(m => m.Id == matchGaps.Key)
                .Select(m => new
                {
                    RawMatchJson = EF.Property<string?>(m, "RawMatchJson"),
                    RawTimelineJson = EF.Property<string?>(m, "RawTimelineJson"),
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (raw?.RawMatchJson is null || raw.RawTimelineJson is null)
            {
                matchesWithoutRawJson++;
                logger.LogWarning("Knowledge backfill: match {MatchId} has no raw JSON — its decisions stay without a snapshot.", matchGaps.Key);
                continue;
            }

            try
            {
                var reconstructed = reconstructor.Reconstruct(raw.RawTimelineJson, raw.RawMatchJson);
                var rows = new List<PlayerKnowledgeState>();

                foreach (var participantGaps in matchGaps.GroupBy(g => (g.ParticipantId, g.Puuid)))
                {
                    var series = reconstructed.ParticipantFrameSeries.SingleOrDefault(s => s.Puuid == participantGaps.Key.Puuid);
                    if (series is null)
                    {
                        logger.LogWarning(
                            "Knowledge backfill: participant {ParticipantId} not found in match {MatchId}'s timeline.",
                            participantGaps.Key.ParticipantId, matchGaps.Key);
                        continue;
                    }

                    var timestamps = participantGaps.Select(g => (long)g.TimestampMs).Distinct().OrderBy(t => t).ToList();
                    var observations = knowledgeEngine.DeriveKnowledgeStates(reconstructed, series.ParticipantId, timestamps);
                    rows.AddRange(observations.Select(o => KnowledgeStateRows.ToEntity(o, participantGaps.Key.ParticipantId)));
                }

                await knowledgeStateRepository.AddRangeAsync(rows, cancellationToken);
                matchesBackfilled++;
                rowsInserted += rows.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                matchesFailed++;
                dbContext.ChangeTracker.Clear();
                logger.LogError(ex, "Knowledge backfill failed for match {MatchId}; it will be retried on the next run.", matchGaps.Key);
            }
        }

        var result = new KnowledgeBackfillResult(gaps.Count, matchesBackfilled, rowsInserted, matchesWithoutRawJson, matchesFailed);
        logger.LogInformation(
            "Knowledge backfill done: {TimestampsMissing} decision timestamps without knowledge, {MatchesBackfilled} matches backfilled, " +
            "{RowsInserted} rows inserted, {MatchesWithoutRawJson} matches without raw JSON, {MatchesFailed} failed.",
            result.TimestampsMissing, result.MatchesBackfilled, result.RowsInserted, result.MatchesWithoutRawJson, result.MatchesFailed);
        return result;
    }
}
