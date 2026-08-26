namespace Clarity.Ingestion.RateLimiting;

public sealed class RateLimiterQueueFullException(int maxQueueDepth)
    : Exception($"Rate limiter queue depth exceeded the configured maximum of {maxQueueDepth}.");
