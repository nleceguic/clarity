using System.Text;

namespace Clarity.AiCoach.Evals;

/// <summary>Writes the eval run to a tracked file (Phase 15 step 7: "visible as an artifact over time, not just a CI green/red signal") — committed alongside the source, overwritten on each run.</summary>
public static class EvalReportWriter
{
    public static void Write(IReadOnlyList<EvalResult> results, string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AI Coach Eval Report");
        sb.AppendLine();
        sb.AppendLine($"Generated: {DateTimeOffset.UtcNow:u}");
        sb.AppendLine();
        sb.AppendLine($"Mode: {(results.Count > 0 ? results[0].Mode : "n/a")}");
        sb.AppendLine();

        var passCount = results.Count(r => r.Passed);
        sb.AppendLine($"**{passCount}/{results.Count} passed**");
        sb.AppendLine();

        foreach (var result in results)
        {
            sb.AppendLine($"## {(result.Passed ? "PASS" : "FAIL")} — {result.Name}");
            sb.AppendLine();
            sb.AppendLine($"- Guardrail fallback used: {result.GuardrailFallbackUsed}");
            sb.AppendLine($"- Cited ids: {(result.CitedIds.Count == 0 ? "none" : string.Join(", ", result.CitedIds))}");
            sb.AppendLine();
            sb.AppendLine("Response:");
            sb.AppendLine("```");
            sb.AppendLine(result.Response);
            sb.AppendLine("```");

            if (result.FailureReasons.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Failure reasons:");
                foreach (var reason in result.FailureReasons)
                {
                    sb.AppendLine($"- {reason}");
                }
            }

            sb.AppendLine();
        }

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, sb.ToString());
    }
}
