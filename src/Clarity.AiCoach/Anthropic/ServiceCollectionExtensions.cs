using Microsoft.Extensions.DependencyInjection;

namespace Clarity.AiCoach.Anthropic;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IAnthropicClient"/> and its named <see cref="System.Net.Http.HttpClient"/>, timeout applied from <see cref="AnthropicOptions.TimeoutSeconds"/>.</summary>
    public static IServiceCollection AddAnthropicClient(
        this IServiceCollection services, Action<AnthropicOptions> configureOptions)
    {
        var options = new AnthropicOptions { ApiKey = string.Empty };
        configureOptions(options);
        services.Configure(configureOptions);
        services.AddHttpClient(AnthropicClient.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
        services.AddTransient<IAnthropicClient, AnthropicClient>();
        return services;
    }
}
