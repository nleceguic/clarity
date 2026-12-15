using Clarity.Api.Localization;
using Clarity.Contracts.Analysis;
using Clarity.Domain.Entities;
using Clarity.Domain.Enums;

namespace Clarity.Api.Services;

public static class AnalysisRunResponseMapper
{
    public static AnalysisRunResponse ToResponse(AnalysisRun run, string locale) => new(
        run.Id,
        run.AccountId,
        run.Kind.ToString(),
        run.Status.ToString(),
        run.CurrentStep?.ToString(),
        run.MatchesTotal,
        run.MatchesFetched,
        run.MatchesSkipped,
        run.MatchesToAnalyze,
        run.MatchesAnalyzed,
        run.MatchesFailed,
        run.Failures.Select(f => new AnalysisRunFailureResponse(f.Stage.ToString(), f.RiotMatchId)).ToList(),
        run.ErrorCode?.ToString(),
        ErrorSummary(run, locale),
        run.CreatedAtUtc,
        run.StartedAtUtc,
        run.UpdatedAtUtc,
        run.CompletedAtUtc);

    private static string? ErrorSummary(AnalysisRun run, string locale) => run.Status switch
    {
        AnalysisRunStatus.Failed => Messages.AnalysisRunFailed(locale, run.ErrorCode ?? AnalysisRunErrorCode.Internal),
        AnalysisRunStatus.PartiallyCompleted => Messages.AnalysisRunPartiallyCompleted(
            locale, run.MatchesFailed, run.Failures.Count(f => f.RiotMatchId is null)),
        _ => null,
    };
}
