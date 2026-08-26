using Clarity.Analysis.Patterns.Models;
using Clarity.Domain.Enums;
using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Tests.Patterns;

internal static class PatternTestFixtures
{
    public static MatchErrorSample Match(DateTimeOffset gameStart, params (ErrorTaxonomyCode Code, string Severity, decimal Confidence)[] errors) => new()
    {
        MatchId = Guid.NewGuid(),
        GameStartUtc = gameStart,
        Errors = errors.Select(e => new ErrorOccurrence { TaxonomyCode = e.Code, Severity = e.Severity, Confidence = new Confidence(e.Confidence) }).ToList(),
    };

    public static MatchErrorSample EmptyMatch(DateTimeOffset gameStart) => new()
    {
        MatchId = Guid.NewGuid(),
        GameStartUtc = gameStart,
        Errors = [],
    };
}
