using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Simulation;

public static class SimulationModule
{
    public static IServiceCollection AddSimulation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IEpisodeRunner, EpisodeRunner>();
        services.AddDbContext<SimulationDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("AiSandBox"),
            npgsql => npgsql
                .MigrationsAssembly("AiSandBox.Migrations")
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, SimulationDbContext.Schema)));
        return services;
    }
}
