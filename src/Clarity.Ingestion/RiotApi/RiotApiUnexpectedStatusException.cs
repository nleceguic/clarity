using System.Net;

namespace Clarity.Ingestion.RiotApi;

/// <summary>
/// Thrown when Riot returns a status code Phase 4 has no modeled outcome for (anything other than
/// 2xx/429/404). Phase 6 (rate limiting/retry) is expected to widen the set of handled statuses;
/// until then, these are treated as genuinely unexpected per the Phase 4 contract.
/// </summary>
public sealed class RiotApiUnexpectedStatusException(HttpStatusCode statusCode, Uri requestUri)
    : Exception($"Riot API returned unexpected status {(int)statusCode} ({statusCode}) for {requestUri}.")
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public Uri RequestUri { get; } = requestUri;

    /// <summary>401/403: Riot rejected the API key (missing, expired or revoked). A configuration problem, not an outage.</summary>
    public bool IsApiKeyRejected => StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
}
