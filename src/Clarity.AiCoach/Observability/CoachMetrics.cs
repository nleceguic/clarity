using System.Diagnostics.Metrics;

namespace Clarity.AiCoach.Observability;

/// <summary>
/// The live-service analogue of "eval pass/fail rate": the golden-dataset eval sweep itself is a
/// CI-only artifact (tests/Clarity.AiCoach.Evals, tracked via its own committed eval-report.md), not
/// something the running service does — this counter tracks the closest real-time signal for the
/// same underlying question against actual player traffic: is the Coach giving grounded answers, or
/// bailing out to the guardrail fallback / reporting the provider unavailable.
/// </summary>
public static class CoachMetrics
{
    private static readonly Meter Meter = new("Clarity.AiCoach");

    public static readonly Counter<long> Answers = Meter.CreateCounter<long>(
        "clarity.aicoach.answers",
        description: "AI Coach answers, tagged by outcome (answered/guardrail_fallback/provider_unavailable).");
}
