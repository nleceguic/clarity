using Microsoft.Extensions.DependencyInjection;

namespace Clarity.Ingestion.MatchIngestion;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMatchIngestion(
        this IServiceCollection services, Action<MatchIngestionOptions>? configure = null)
    {
        var options = new MatchIngestionOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddScoped<IMatchIngestionJob, MatchIngestionJob>();
        return services;
    }
}
