using AiSandBox.Decision.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Decision;

public static class DecisionModule
{
    public static IServiceCollection AddDecision(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IDecisionService, DecisionService>();
        return services;
    }
}
