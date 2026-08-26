namespace Clarity.Contracts.Analysis;

/// <summary>
/// POST /api/v1/analysis/run and GET /api/v1/analysis/{id} share this shape (Phase 14 design
/// decision — see the completion report's "ambiguity resolved" notes: there is no persisted
/// analysis-run table, so a run is computed synchronously and only tracked in an in-memory store for
/// the lifetime of this process). <see cref="IsAvailable"/> is false or <see cref="RunId"/>-less runs
/// are Guid.Empty when the player has no <c>PlayerProfile</c> yet — 200 with an explicit
/// "insufficient data" shape, never an error (Spec §14's "insufficient data" contract).
/// </summary>
public sealed record AnalysisRunResponse(
    Guid RunId,
    string Status,
    bool IsAvailable,
    string? UnavailableReason,
    int PatternsComputed,
    int RootCausesComputed,
    int PreventionRulesGenerated,
    DateTimeOffset ComputedAtUtc);
