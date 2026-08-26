namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Outcome of a single Riot API call. Success/RateLimited/NotFound/ParseError are all expected,
/// non-exceptional outcomes — callers pattern-match on the concrete nested type rather than
/// catching exceptions. Genuinely unexpected failures (unmapped HTTP status, network unreachable)
/// still throw — see <see cref="RiotApiUnexpectedStatusException"/>.
/// </summary>
public abstract record RiotApiResult<T>
{
    private RiotApiResult()
    {
    }

    public sealed record Success(T Value) : RiotApiResult<T>;

    public sealed record RateLimited(TimeSpan? RetryAfter) : RiotApiResult<T>;

    public sealed record NotFound : RiotApiResult<T>;

    public sealed record ParseError(string Message) : RiotApiResult<T>;
}
