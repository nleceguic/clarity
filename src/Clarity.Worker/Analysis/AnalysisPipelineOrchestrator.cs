using System.Diagnostics;
using System.Text.Json;
using Clarity.Analysis.Decisions;
using Clarity.Analysis.Errors;
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Json;
using Clarity.Analysis.Knowledge;
using Clarity.Analysis.Knowledge.Models;
using Clarity.Analysis.Patterns;
using Clarity.Analysis.Patterns.Models;
using Clarity.Analysis.Prevention;
using Clarity.Analysis.Prevention.Models;
using Clarity.Domain.Entities;
using Clarity.Persistence;
using Clarity.Persistence.Entities;
using Clarity.Persistence.Locking;
using Clarity.Persistence.Repositories;
using Clarity.Worker.Analysis.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clarity.Worker.Analysis;

public interface IAnalysisPipelineOrchestrator
{
    /// <summary>Reads a match's raw JSON, reconstructs its timeline, and persists the result. Returns false (logged, not thrown) if the match has no raw JSON yet to reconstruct from.</summary>
    Task<bool> ReconstructAndPersistAsync(Guid matchId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pattern Engine step (Spec §16) — recomputes every player's cross-match error/strength
    /// patterns from already-persisted Error/Strength records. Deliberately NOT called from
    /// <see cref="ReconstructAndPersistAsync"/> — the caller (Clarity.Worker's ingestion batch
    /// coordinator) runs this once after a whole ingestion batch finishes, not redundantly after
    /// every single match.
    /// </summary>
    Task RecomputePatternsForAllPlayersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The same Pattern Engine, Root Cause and Prevention Rule step for one player, in the player's
    /// preferred locale. A no-op when the player has no PlayerProfile yet or too few analyzed matches.
    /// </summary>
    Task RecomputePatternsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
}

public sealed class AnalysisPipelineOrchestrator(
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
    IPatternEngine patternEngine,
    IRootCauseEngine rootCauseEngine,
    IDecisionPointRepository decisionPointRepository,
    IPatternRepository patternRepository,
    IRootCauseRepository rootCauseRepository,
    IPreventionRuleRepository preventionRuleRepository,
    IPlayerRepository playerRepository,
    IAdvisoryLock advisoryLock,
    ILogger<AnalysisPipelineOrchestrator> logger) : IAnalysisPipelineOrchestrator
{
    public async Task<bool> ReconstructAndPersistAsync(Guid matchId, CancellationToken cancellationToken = default)
    {
        // IMatchRepository exposes no getter for the raw JSON shadow properties (Phase 6 kept
        // them insert-only and off the public Match entity), and extending it is out of this
        // phase's scope (Persistence changes here are ReconstructedTimeline-only) — querying the
        // shadow properties directly via EF.Property is the pragmatic alternative, same pattern
        // Phase 6's RecurringIngestionScheduler used for IAccountRepository's missing "get all".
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

        // The hourly job and an analysis run can pick the same pending match at once. The "participant
        // already analyzed" checks below are only safe while no one else is writing this match's rows.
        await using var matchLock = await advisoryLock.AcquireAsync(AdvisoryLockKeys.MatchAnalysis(matchId), cancellationToken);

        var reconstructStopwatch = Stopwatch.StartNew();
        var reconstructed = reconstructor.Reconstruct(raw.RawTimelineJson, raw.RawMatchJson);

        var entity = new ReconstructedTimeline
        {
            MatchId = matchId,
            EngineVersion = GameStateReconstructor.CurrentEngineVersion,
            ParticipantFramesJson = JsonSerializer.Serialize(reconstructed.ParticipantFrameSeries, GameStateJsonOptions.Default),
            NormalizedEventsJson = JsonSerializer.Serialize(reconstructed.Events, GameStateJsonOptions.Default),
            ComputedAtUtc = DateTimeOffset.UtcNow,
        };

        await reconstructedTimelineRepository.UpsertAsync(entity, cancellationToken);
        RecordStageDuration("reconstruct", reconstructStopwatch);

        logger.LogInformation(
            "Reconstructed timeline for match {MatchId}: {SeriesCount} participant series, {EventCount} events.",
            matchId, reconstructed.ParticipantFrameSeries.Count, reconstructed.Events.Count);

        var knowledgeStopwatch = Stopwatch.StartNew();
        await DeriveAndPersistKnowledgeAsync(matchId, reconstructed, cancellationToken);
        RecordStageDuration("knowledge", knowledgeStopwatch);

        var decisionsStopwatch = Stopwatch.StartNew();
        await DetectScoreAndPersistDecisionsAsync(matchId, reconstructed, cancellationToken);
        RecordStageDuration("decisions", decisionsStopwatch);

        // Only once both stages are written: a pass that throws leaves the participants pending.
        var analyzedAt = DateTimeOffset.UtcNow;
        foreach (var participant in await participantRepository.GetByMatchIdAsync(matchId, cancellationToken))
        {
            if (reconstructed.ParticipantFrameSeries.Any(s => s.Puuid == participant.Puuid))
            {
                await participantRepository.MarkAnalyzedAsync(participant.Id, CurrentAnalysisVersions.Value, analyzedAt, cancellationToken);
            }
        }

        return true;
    }

    private static void RecordStageDuration(string stage, Stopwatch stopwatch) =>
        AnalysisMetrics.StageDurationMs.Record(stopwatch.Elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("stage", stage));

    /// <summary>
    /// Player Knowledge Engine step (Spec §13), run for whichever of the match's ten participants
    /// already have an ingested <see cref="Participant"/> row — the FK the schema requires. No
    /// ingestion step currently populates that table (a known, accepted gap — see the Phase 8
    /// completion summary), so today this loop is a documented no-op; it activates automatically,
    /// with no further changes needed here, once participants are ingested upstream.
    /// </summary>
    private async Task DeriveAndPersistKnowledgeAsync(
        Guid matchId, Clarity.Analysis.GameState.Models.ReconstructedTimeline reconstructed, CancellationToken cancellationToken)
    {
        var participants = await participantRepository.GetByMatchIdAsync(matchId, cancellationToken);
        if (participants.Count == 0)
        {
            logger.LogInformation(
                "Match {MatchId} has no ingested Participant rows yet — skipping knowledge derivation.", matchId);
            return;
        }

        var states = new List<PlayerKnowledgeState>();

        foreach (var series in reconstructed.ParticipantFrameSeries)
        {
            var participant = participants.SingleOrDefault(p => p.Puuid == series.Puuid);
            if (participant is null)
            {
                continue;
            }

            // Analysis rows are immutable (Spec §11) and nothing deletes them: a participant that already
            // has knowledge from this engine version keeps it, so running this stage again appends
            // nothing. An older version's rows stay; this version's are stored next to them.
            if (await knowledgeStateRepository.AnyForParticipantAsync(participant.Id, PlayerKnowledgeEngine.CurrentEngineVersion, cancellationToken))
            {
                logger.LogInformation("Participant {ParticipantId} already has knowledge states from this engine version — not re-deriving them.", participant.Id);
                continue;
            }

            // Decision timestamps are persisted alongside frame boundaries so each decision point's
            // knowledge snapshot is read back exactly as computed. The detector is pure, so running it
            // here yields the same timestamps the decisions stage below persists.
            var decisionTimestamps = decisionPointDetector
                .DetectDecisionPoints(reconstructed, series.ParticipantId, [])
                .Select(c => c.TimestampMs);
            var observations = knowledgeEngine.DeriveKnowledgeStates(
                reconstructed, series.ParticipantId, KnowledgeStateRows.QueryTimestamps(series, decisionTimestamps));
            states.AddRange(observations.Select(observation => KnowledgeStateRows.ToEntity(observation, participant.Id)));
        }

        await knowledgeStateRepository.AddRangeAsync(states, cancellationToken);

        logger.LogInformation(
            "Derived and persisted {StateCount} knowledge states for match {MatchId} across {ParticipantCount} linked participants.",
            states.Count, matchId, participants.Count);
    }

    /// <summary>
    /// Decision Engine step (Spec §14, Phase 9a MVP subset: gank, invade, objective contest, recall,
    /// reset). Runs under the same linked-<see cref="Participant"/> gate as
    /// <see cref="DeriveAndPersistKnowledgeAsync"/> — see that method's doc comment for why.
    /// </summary>
    private async Task DetectScoreAndPersistDecisionsAsync(
        Guid matchId, Clarity.Analysis.GameState.Models.ReconstructedTimeline reconstructed, CancellationToken cancellationToken)
    {
        var participants = await participantRepository.GetByMatchIdAsync(matchId, cancellationToken);
        if (participants.Count == 0)
        {
            logger.LogInformation(
                "Match {MatchId} has no ingested Participant rows yet — skipping decision detection.", matchId);
            return;
        }

        var decisionPointCount = 0;

        foreach (var series in reconstructed.ParticipantFrameSeries)
        {
            var participant = participants.SingleOrDefault(p => p.Puuid == series.Puuid);
            if (participant is null)
            {
                continue;
            }

            // Same rule as the knowledge stage: never append a second set of decision points for one version.
            if (await decisionPointRepository.AnyForParticipantAsync(participant.Id, DecisionPointDetector.CurrentEngineVersion, cancellationToken))
            {
                logger.LogInformation("Participant {ParticipantId} already has decision points from this engine version — not re-detecting them.", participant.Id);
                continue;
            }

            var candidates = decisionPointDetector.DetectDecisionPoints(reconstructed, series.ParticipantId, []);
            if (candidates.Count == 0)
            {
                continue;
            }

            var knowledge = knowledgeEngine.DeriveKnowledgeStates(
                reconstructed, series.ParticipantId, candidates.Select(c => c.TimestampMs).Distinct().ToList());

            // Consistently good farming efficiency (Spec §16) has no single decision point of its
            // own to attach to, but the schema requires every Strength row to reference one (Spec
            // §11: DecisionPoint 0—N Strength) — anchored to this participant's earliest decision
            // point in the match, a documented schema-driven compromise, not a fabricated linkage.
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

        logger.LogInformation(
            "Detected and persisted {DecisionPointCount} decision points for match {MatchId} across {ParticipantCount} linked participants.",
            decisionPointCount, matchId, participants.Count);
    }

    /// <summary>
    /// Pattern Engine step (Spec §16). Runs once per player, not once per match — called by
    /// Clarity.Worker's ingestion batch coordinator after a full batch completes (see
    /// <c>RecurringIngestionScheduler.RunForAllLinkedAccountsAsync</c>), never from
    /// <see cref="ReconstructAndPersistAsync"/>. Gated on an existing <c>PlayerProfile</c> row —
    /// the same FK-existence gate every cross-match aggregate in this codebase has used since Phase
    /// 8 (nothing populates PlayerProfile automatically yet; this step is a documented no-op until
    /// that exists, and activates automatically once it does).
    /// </summary>
    public async Task RecomputePatternsForAllPlayersAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var playerIds = await patternRepository.GetPlayerIdsWithProfileAsync(cancellationToken);
            if (playerIds.Count == 0)
            {
                logger.LogInformation("No players have a PlayerProfile yet — skipping pattern recomputation.");
                return;
            }

            foreach (var playerId in playerIds)
            {
                await using var playerLock = await advisoryLock.AcquireAsync(AdvisoryLockKeys.PlayerAggregates(playerId), cancellationToken);
                await RecomputePatternsForPlayerAsync(playerId, cancellationToken);
            }
        }
        finally
        {
            RecordStageDuration("patterns", stopwatch);
        }
    }

    public async Task RecomputePatternsForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var playerProfileId = await patternRepository.GetPlayerProfileIdAsync(playerId, cancellationToken);
        if (playerProfileId is null)
        {
            return;
        }

        // The one place this scheduled batch has no per-request locale — read the player's own
        // persisted preference (set whenever they toggle the frontend's ES/EN switch) instead.
        var locale = await playerRepository.GetPreferredLocaleAsync(playerId, cancellationToken);

        var errorRecords = await patternRepository.GetErrorRecordsForPlayerAsync(playerId, cancellationToken);
        var matchSamples = errorRecords
            .GroupBy(r => r.MatchId)
            .Select(g => new MatchErrorSample
            {
                MatchId = g.Key,
                GameStartUtc = g.First().GameStartUtc,
                Errors = g.Select(r => new ErrorOccurrence
                {
                    TaxonomyCode = r.TaxonomyCode,
                    Severity = r.Severity,
                    Confidence = r.Confidence,
                }).ToList(),
            })
            .ToList();

        var result = patternEngine.ComputeErrorPatterns(matchSamples, PatternEngine.DefaultMinimumSample);
        if (result is InsufficientDataResult insufficient)
        {
            logger.LogInformation(
                "Player {PlayerId} has {GamesSampled} analyzed matches — below the {MinimumRequired}-match threshold, skipping pattern computation.",
                playerId, insufficient.GamesSampled, insufficient.MinimumRequired);
            return;
        }

        var patternList = (PatternListResult)result;
        foreach (var computed in patternList.Patterns)
        {
            var pattern = new Pattern
            {
                Id = Guid.NewGuid(),
                PlayerProfileId = playerProfileId.Value,
                TaxonomyCode = Enum.Parse<Domain.Enums.ErrorTaxonomyCode>(computed.Code),
                Occurrences = computed.Occurrences,
                GamesAffected = computed.GamesAffected,
                GamesSampled = computed.GamesSampled,
                Trend = computed.Trend,
                Impact = computed.Impact,
                Confidence = computed.Confidence,
            };

            await patternRepository.UpsertAsync(pattern, cancellationToken);
        }

        logger.LogInformation(
            "Recomputed {PatternCount} error patterns for player {PlayerId} across {GamesSampled} analyzed matches.",
            patternList.Patterns.Count, playerId, matchSamples.Count);

        // UpsertAsync updates an existing row in place (keeping its original id) rather than the
        // freshly-generated id built above, so the authoritative PatternId for each taxonomy code has
        // to be re-read back rather than assumed — re-fetching here also keeps this step decoupled
        // from PatternRepository's own persistence details, which this phase's constraints don't
        // authorize changing.
        var persistedPatterns = await patternRepository.GetByPlayerProfileIdAsync(playerProfileId.Value, cancellationToken);
        foreach (var computed in patternList.Patterns)
        {
            var persisted = persistedPatterns.SingleOrDefault(p => p.TaxonomyCode.ToString() == computed.Code);
            if (persisted is not null)
            {
                await DetermineRootCauseAndGeneratePreventionRuleAsync(persisted, computed, locale, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Spec §17.1/§17.2 wiring: runs the Root Cause Engine for one freshly-recomputed pattern and,
    /// when a deterministic rule matched, generates its paired Prevention Rule automatically. No
    /// evidence-ratio computation (e.g. "WavePushProximityRatio") exists anywhere yet — no wave-state,
    /// vision-timing, or gold-at-reset aggregate is persisted across matches today — so
    /// <see cref="RootCauseEvidence.EvidenceRatios"/> is empty here, meaning every real call currently
    /// resolves to the explicit <see cref="MetricClassification.Unavailable"/> tier. This is the same
    /// "the wiring is correct and activates automatically once the upstream data exists" resolution
    /// used for every FK-existence gate since Phase 8 — it is not silently faked, and it is not
    /// persisted for that same reason (an Unavailable root cause on every pattern would be noise, not
    /// signal; see the method body).
    /// </summary>
    private async Task DetermineRootCauseAndGeneratePreventionRuleAsync(Pattern pattern, ComputedPattern computed, string locale, CancellationToken cancellationToken)
    {
        var evidence = new RootCauseEvidence
        {
            Pattern = new PatternSummary
            {
                PatternId = pattern.Id,
                TaxonomyCode = pattern.TaxonomyCode,
                Occurrences = pattern.Occurrences,
                GamesAffected = pattern.GamesAffected,
                GamesSampled = pattern.GamesSampled,
                Trend = pattern.Trend,
                Impact = pattern.Impact,
                Confidence = pattern.Confidence,
            },
            EvidenceRatios = new Dictionary<string, decimal>(),
        };

        var rootCauseResult = await rootCauseEngine.DetermineRootCauseAsync(evidence, locale, cancellationToken);
        if (rootCauseResult.Classification == Domain.Enums.MetricClassification.Unavailable)
        {
            return;
        }

        var rootCause = new RootCause
        {
            Id = Guid.NewGuid(),
            PatternId = pattern.Id,
            CauseDescription = rootCauseResult.CauseDescription,
            Classification = rootCauseResult.Classification,
            Confidence = rootCauseResult.Confidence,
            EngineVersion = DecisionPointDetector.CurrentEngineVersion,
        };

        await rootCauseRepository.UpsertAsync(rootCause, cancellationToken);

        // Deterministic rule-code match gets the canned template; an AI-interpreted hypothesis (no
        // RuleCode — see RootCauseEngine's doc comment) still gets a real rule, built from the AI's
        // own already-computed cause text rather than left as a dead end (Spec §17.2's intent — every
        // computed cause should give the player something to act on).
        var ruleDescription = rootCauseResult.RuleCode is not null
            ? PreventionRuleGenerator.GenerateRuleDescription(rootCauseResult.RuleCode, locale)
            : rootCauseResult.Classification == Domain.Enums.MetricClassification.AiInterpreted
                ? PreventionRuleGenerator.GenerateFromAiHypothesis(
                    pattern.TaxonomyCode, pattern.Occurrences, pattern.GamesSampled, rootCauseResult.CauseDescription, locale)
                : null;
        if (ruleDescription is null)
        {
            return;
        }

        // Generated once per pattern, never regenerated — an existing rule may already carry
        // user-facing state (accepted as a TrainingGoal, retired) that a blind overwrite would erase.
        var existingRule = await preventionRuleRepository.GetByPatternIdAsync(pattern.Id, cancellationToken);
        if (existingRule is not null)
        {
            return;
        }

        var preventionRule = new PreventionRule
        {
            Id = Guid.NewGuid(),
            PatternId = pattern.Id,
            Description = ruleDescription,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };

        await preventionRuleRepository.AddAsync(preventionRule, cancellationToken);
    }
}
