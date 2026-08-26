using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.RiotApi;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IRiotApiClient"/> and its named <see cref="System.Net.Http.HttpClient"/> ("RiotApi"). No rate limiting/retry policy attached here — Phase 6 scope.</summary>
    public static IServiceCollection AddRiotApiClient(
        this IServiceCollection services, Action<RiotApiOptions> configureOptions)
    {
        services.Configure(configureOptions);
        services.AddHttpClient(RiotApiClient.HttpClientName);
        services.AddTransient<IRiotApiClient, RiotApiClient>();
        return services;
    }
}
