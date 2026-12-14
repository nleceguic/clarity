using System.Text;

namespace Clarity.AiCoach.Evals;

/// <summary>
/// Writes the eval run to a tracked file (Phase 15 step 7: "visible as an artifact over time, not just a
/// CI green/red signal") — committed alongside the source. The file is only rewritten when the results
/// differ from the ones already in it, so a run with identical results leaves the working tree clean
/// instead of changing just the "Generated:" timestamp.
/// </summary>
public static class EvalReportWriter
{
    private const string GeneratedPrefix = "Generated: ";

    /// <summary>Returns true if the file was written, false if it already held the same results.</summary>
    public static bool Write(IReadOnlyList<EvalResult> results, string filePath) =>
        Write(results, filePath, DateTimeOffset.UtcNow);

    public static bool Write(IReadOnlyList<EvalResult> results, string filePath, DateTimeOffset generatedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AI Coach Eval Report");
        sb.AppendLine();
        sb.AppendLine($"{GeneratedPrefix}{generatedAt:u}");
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

        var content = sb.ToString();
        if (File.Exists(filePath) && WithoutTimestamp(File.ReadAllText(filePath)) == WithoutTimestamp(content))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, content);
        return true;
    }

    private static string WithoutTimestamp(string report) =>
        string.Join('\n', report.ReplaceLineEndings("\n").Split('\n').Where(line => !line.StartsWith(GeneratedPrefix, StringComparison.Ordinal)));
}
