using System.Diagnostics.Metrics;

namespace Clarity.Worker.Analysis.Observability;

public static class AnalysisMetrics
{
    private static readonly Meter Meter = new("Clarity.Analysis");

    public static readonly Histogram<double> StageDurationMs = Meter.CreateHistogram<double>(
        "clarity.analysis.stage_duration",
        unit: "ms",
        description: "Duration of each analysis pipeline stage, tagged by stage (reconstruct/knowledge/decisions/patterns).");
}
