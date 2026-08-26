using Xunit;

namespace Clarity.AiCoach.Evals;

/// <summary>The eval harness's xUnit entry point (Phase 15 step 7) — running the test suite runs the golden dataset and (re)writes the tracked report at <c>EvalResults/eval-report.md</c>.</summary>
public sealed class EvalHarnessTests
{
    private static readonly string ReportPath =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "EvalResults", "eval-report.md"));

    [Fact]
    public async Task GoldenDataset_AllExamplesPass()
    {
        var results = await EvalRunner.RunAllAsync();
        EvalReportWriter.Write(results, ReportPath);

        var failures = results.Where(r => !r.Passed).ToList();
        Assert.True(
            failures.Count == 0,
            "Eval failures:\n" + string.Join("\n", failures.Select(f => $"- {f.Name}: {string.Join("; ", f.FailureReasons)}")));
    }

    [Fact]
    public void GoldenDataset_CoversAllFourMvpQuestionsFromSpec27Point8()
    {
        var names = GoldenDataset.Examples.Select(e => e.Name).ToList();

        Assert.Contains(names, n => n.Contains("Why did I lose", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.Contains("doing repeatedly", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.Contains("good at", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.Contains("improving", StringComparison.OrdinalIgnoreCase));
    }
}
