using Xunit;

namespace Clarity.AiCoach.Evals;

public sealed class EvalReportWriterTests : IDisposable
{
    private static readonly DateTimeOffset FirstRun = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondRun = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"eval-report-{Guid.NewGuid()}");

    private string ReportPath => Path.Combine(_directory, "eval-report.md");

    private static EvalResult Result(bool passed, string response = "Answer [cite:x].") =>
        new("Why did I lose match X?", passed, "OFFLINE", response, [], false, passed ? [] : ["Missing required content"]);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Write_NoExistingFile_WritesIt()
    {
        Assert.True(EvalReportWriter.Write([Result(true)], ReportPath, FirstRun));

        Assert.Contains("Generated: 2026-12-01 10:00:00Z", File.ReadAllText(ReportPath));
    }

    [Fact]
    public void Write_SameResults_LeavesFileAndTimestampUntouched()
    {
        EvalReportWriter.Write([Result(true)], ReportPath, FirstRun);
        var before = File.ReadAllText(ReportPath);

        Assert.False(EvalReportWriter.Write([Result(true)], ReportPath, SecondRun));

        Assert.Equal(before, File.ReadAllText(ReportPath));
    }

    [Fact]
    public void Write_DifferentResults_RewritesWithNewTimestamp()
    {
        EvalReportWriter.Write([Result(true)], ReportPath, FirstRun);

        Assert.True(EvalReportWriter.Write([Result(false)], ReportPath, SecondRun));

        var report = File.ReadAllText(ReportPath);
        Assert.Contains("Generated: 2026-12-02 10:00:00Z", report);
        Assert.Contains("FAIL", report);
    }

    [Fact]
    public void Write_SameResultsWithCrlfLineEndings_IsStillTreatedAsUnchanged()
    {
        EvalReportWriter.Write([Result(true)], ReportPath, FirstRun);
        File.WriteAllText(ReportPath, File.ReadAllText(ReportPath).ReplaceLineEndings("\r\n"));

        Assert.False(EvalReportWriter.Write([Result(true)], ReportPath, SecondRun));
    }
}
