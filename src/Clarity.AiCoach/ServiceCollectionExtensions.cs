using Clarity.AiCoach.Context;
using Microsoft.Extensions.DependencyInjection;

namespace Clarity.AiCoach;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ICoachContextBuilder"/> and <see cref="ICoachService"/>. The host is responsible for registering <see cref="Anthropic.IAnthropicClient"/> (via <c>AddAnthropicClient</c>) and every Clarity.Persistence repository this module reads from — the same split every other module in this codebase uses.</summary>
    public static IServiceCollection AddAiCoach(this IServiceCollection services)
    {
        services.AddScoped<ICoachContextBuilder, CoachContextBuilder>();
        services.AddScoped<ICoachService, CoachService>();
        return services;
    }
}
