using System.Diagnostics.Metrics;

namespace Clarity.Ingestion.Observability;

/// <summary>
/// One instrumentation point shared by every caller of <c>MatchIngestionJob.IngestRecentMatchesAsync</c>
/// — both the Worker's scheduled recurring job and its <c>AnalysisRunJob</c> (the runs the Api queues for
/// <c>POST /accounts/{id}/ingest</c> and account linking) funnel through that one method, so this single
/// counter covers both.
/// </summary>
public static class IngestionMetrics
{
    private static readonly Meter Meter = new("Clarity.Ingestion");

    public static readonly Counter<long> JobsCompleted = Meter.CreateCounter<long>(
        "clarity.ingestion.jobs",
        description: "Match ingestion job completions, tagged by outcome (success/failure).");
}
