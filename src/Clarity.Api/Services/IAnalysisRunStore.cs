using Clarity.Contracts.Analysis;

namespace Clarity.Api.Services;

/// <summary>
/// Tracks completed <c>POST /api/v1/analysis/run</c> results so <c>GET /api/v1/analysis/{id}</c> has
/// something to poll. There is no persisted <c>analysis_runs</c> table (Phase 14's constraints don't
/// authorize a new entity/migration for this) — every run is computed fully synchronously already, so
/// this store exists only to give the run/poll contract a real backing, not to make the run itself
/// asynchronous. Explicit MVP limitation: in-memory, per-process — a restart or a second API instance
/// loses/never sees runs recorded elsewhere. A real "analysis_runs" table is the natural next step
/// before this matters (multi-instance deployment or needing run history to survive a restart).
/// </summary>
public interface IAnalysisRunStore
{
    void Save(AnalysisRunRecord record);
    AnalysisRunRecord? Get(Guid runId);
}

public sealed record AnalysisRunRecord(Guid RunId, Guid PlayerId, AnalysisRunResponse Response);
