using System.Text.Json;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Domain.Entities;
using Clarity.Persistence;
using Clarity.Persistence.Entities;
using Clarity.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Clarity.Api.Services;

public interface IMatchAnalysisRunner
{
    /// <summary>Reads a match's raw JSON, reconstructs its timeline, derives knowledge states, and
    /// detects/scores/persists decision points. Returns false (logged, not thrown) if the match has
    /// no raw JSON yet, or no ingested <see cref="Participant"/> row to anchor the analysis to.</summary>
    Task<bool> AnalyzeAsync(Guid matchId, CancellationToken cancellationToken = default);
}

/// <summary>
/// On-demand mirror of <c>Clarity.Worker.Analysis.AnalysisPipelineOrchestrator.ReconstructAndPersistAsync</c>
/// (reconstruction + knowledge derivation + decision detection stages only — pattern/root-cause/
/// prevention-rule computation is <see cref="PlayerAnalysisRunner"/>'s job), triggered synchronously
/// right after ingestion instead of waiting for Worker's hourly recurring job. Same deliberate
/// duplication-over-cross-referencing-Worker this file's sibling already established.
/// </summary>
public sealed class MatchAnalysisRunner(
    ClarityDbContext dbContext,
    IGameStateReconstructor reconstructor,
    IReconstructedTimelineRepository reconstructedTimelineRepository,
    IPlayerKnowledgeEngine knowledgeEngine,
    IParticipantRepository participantRepository,
    IPlayerKnowledgeStateRepository knowledgeStateRepository,
    IDecisionPointDetector decisionPointDetector,
    IDecisionScorer decisionScorer,
    IDecisionQualityClassifier decisionQualityClassifier,
    IErrorClassifier errorClassifier,
    IStrengthClassifier strengthClassifier,
    IDecisionPointRepository decisionPointRepository,
    ILogger<MatchAnalysisRunner> logger) : IMatchAnalysisRunner
{
    public async Task<bool> AnalyzeAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        var raw = await dbContext.Matches
            .Where(m => m.Id == matchId)
            .Select(m => new
            {
                RawMatchJson = EF.Property<string?>(m, "RawMatchJson"),
                RawTimelineJson = EF.Property<string?>(m, "RawTimelineJson"),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (raw?.RawMatchJson is null || raw.RawTimelineJson is null)
        {
            logger.LogWarning("Match {MatchId} has no raw match/timeline JSON to reconstruct from yet.", matchId);
            return false;
        }

        var participants = await participantRepository.GetByMatchIdAsync(matchId, cancellationToken);
        if (participants.Count == 0)
        {
            logger.LogInformation("Match {MatchId} has no ingested Participant rows yet — skipping analysis.", matchId);
            return false;
        }

        var reconstructed = reconstructor.Reconstruct(raw.RawTimelineJson, raw.RawMatchJson);

        var timeline = new ReconstructedTimeline
        {
            MatchId = matchId,
            EngineVersion = GameStateReconstructor.CurrentEngineVersion,
            ParticipantFramesJson = JsonSerializer.Serialize(reconstructed.ParticipantFrameSeries, GameStateJsonOptions.Default),
            NormalizedEventsJson = JsonSerializer.Serialize(reconstructed.Events, GameStateJsonOptions.Default),
            ComputedAtUtc = DateTimeOffset.UtcNow,
        };
        await reconstructedTimelineRepository.UpsertAsync(timeline, cancellationToken);

        var states = new List<PlayerKnowledgeState>();
        var decisionPointCount = 0;

        foreach (var series in reconstructed.ParticipantFrameSeries)
        {
            var participant = participants.SingleOrDefault(p => p.Puuid == series.Puuid);
            if (participant is null)
            {
                continue;
            }

            var candidates = decisionPointDetector.DetectDecisionPoints(reconstructed, series.ParticipantId, []);

            // Analysis rows are immutable (Spec §11) and nothing deletes them, so a participant that
            // already has knowledge or decision points keeps them: analyzing the same match again must
            // not append a second copy.
            if (await knowledgeStateRepository.AnyForParticipantAsync(participant.Id, cancellationToken))
            {
                logger.LogInformation("Participant {ParticipantId} already has knowledge states — not re-deriving them.", participant.Id);
            }
            else
            {
                var observations = knowledgeEngine.DeriveKnowledgeStates(
                    reconstructed, series.ParticipantId, KnowledgeStateRows.QueryTimestamps(series, candidates.Select(c => c.TimestampMs)));
                states.AddRange(observations.Select(observation => KnowledgeStateRows.ToEntity(observation, participant.Id)));
            }

            if (candidates.Count == 0)
            {
                continue;
            }

            if (await decisionPointRepository.AnyForParticipantAsync(participant.Id, cancellationToken))
            {
                logger.LogInformation("Participant {ParticipantId} already has decision points — not re-detecting them.", participant.Id);
                continue;
            }

            var knowledge = knowledgeEngine.DeriveKnowledgeStates(
                reconstructed, series.ParticipantId, candidates.Select(c => c.TimestampMs).Distinct().ToList());

            var jungleClearStrengths = strengthClassifier.ClassifyJungleClearEfficiency(reconstructed, series.ParticipantId);
            var earliestCandidate = candidates.OrderBy(c => c.TimestampMs).First();

            foreach (var candidate in candidates)
            {
                var score = decisionScorer.ScoreDecision(reconstructed, series.ParticipantId, candidate, knowledge);
                var quality = decisionQualityClassifier.Classify(score.ObservableScore, score.Confidence);

                var decisionPointId = Guid.NewGuid();
                var decisionPoint = new DecisionPoint
                {
                    Id = decisionPointId,
                    ParticipantId = participant.Id,
                    TimestampMs = (int)candidate.TimestampMs,
                    Type = candidate.Type,
                    ObservableScore = score.ObservableScore,
                    TrueStateScore = score.TrueStateScore,
                    Quality = quality,
                    Confidence = score.Confidence,
                    EngineVersion = DecisionPointDetector.CurrentEngineVersion,
                };

                var decision = new Decision
                {
                    Id = Guid.NewGuid(),
                    DecisionPointId = decisionPointId,
                    ActionDescription = candidate.ActionDescription,
                    ActionTimestampMs = (int)candidate.TimestampMs,
                };

                var alternatives = score.Alternatives.Select(alt => new Alternative
                {
                    Id = Guid.NewGuid(),
                    DecisionPointId = decisionPointId,
                    Description = alt.Description,
                    CounterfactualValue = alt.CounterfactualValue,
                    Confidence = alt.Confidence,
                    EngineVersion = DecisionPointDetector.CurrentEngineVersion,
                }).ToList();

                var classifiedErrors = errorClassifier.Classify(reconstructed, series.ParticipantId, candidate, score, quality);
                var errors = classifiedErrors.Select(e => new Error
                {
                    Id = Guid.NewGuid(),
                    DecisionPointId = decisionPointId,
                    TaxonomyCode = e.TaxonomyCode,
                    Severity = e.Severity,
                    EvidenceEventIds = e.EvidenceEventIds,
                    ProbableCause = e.ProbableCause,
                    Confidence = e.Confidence,
                    EngineVersion = DecisionPointDetector.CurrentEngineVersion,
                }).ToList();

                var classifiedStrengths = strengthClassifier.Classify(reconstructed, series.ParticipantId, candidate, score, quality).ToList();
                if (ReferenceEquals(candidate, earliestCandidate))
                {
                    classifiedStrengths.AddRange(jungleClearStrengths);
                }

                var strengths = classifiedStrengths.Select(s => new Strength
                {
                    Id = Guid.NewGuid(),
                    DecisionPointId = decisionPointId,
                    Category = s.Category,
                    EvidenceEventIds = s.EvidenceEventIds,
                    Confidence = s.Confidence,
                    EngineVersion = DecisionPointDetector.CurrentEngineVersion,
                }).ToList();

                await decisionPointRepository.AddAggregateAsync(decisionPoint, decision, alternatives, errors, strengths, cancellationToken);
                decisionPointCount++;
            }
        }

        await knowledgeStateRepository.AddRangeAsync(states, cancellationToken);

        logger.LogInformation(
            "Analyzed match {MatchId}: {SeriesCount} participant series, {StateCount} knowledge states, {DecisionPointCount} decision points.",
            matchId, reconstructed.ParticipantFrameSeries.Count, states.Count, decisionPointCount);

        return true;
    }
}
