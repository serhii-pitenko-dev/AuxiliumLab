using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Simulation;

public static class SimulationModule
{
    public static IServiceCollection AddSimulation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IEpisodeRunner, EpisodeRunner>();
        return services;
    }
}
