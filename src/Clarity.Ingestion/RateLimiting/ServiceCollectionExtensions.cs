using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.RateLimiting;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTokenBucketLimiter(
        this IServiceCollection services, Action<RateLimiterOptions>? configure = null, RateLimiterOptions? defaults = null)
    {
        var options = defaults ?? new RateLimiterOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ITokenBucketLimiter, TokenBucketLimiter>();
        return services;
    }
}
