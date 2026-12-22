using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Commands.CancelSeries;
using AiSandBox.Simulation.Application.Commands.ResumeSeries;
using AiSandBox.Simulation.Application.Commands.StartSeries;
using AiSandBox.Simulation.Application.Commands.StopAllSeries;
using AiSandBox.Simulation.Application.Commands.StopSeries;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AiSandBox.Simulation;

public static class SimulationModule
{
    /// <summary>
    /// The caller also registers logging and an <see cref="IDecisionService"/>, unless it needs only the database. A
    /// <see cref="TimeProvider"/> or <see cref="ProcessorCount"/> of its own replaces the one of this computer.
    /// </summary>
    public static IServiceCollection AddSimulation(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new ProcessorCount(Environment.ProcessorCount));

        services.AddSingleton<IEpisodeRunner, EpisodeRunner>();
        services.AddSingleton<SeriesDatabase>();
        services.AddSingleton<SeriesCoordinator>();
        services.AddSingleton<ISeriesWorker, SeriesWorker>();

        services.AddSingleton<IStartSeries, StartSeriesHandler>();
        services.AddSingleton<IStopSeries, StopSeriesHandler>();
        services.AddSingleton<IStopAllSeries, StopAllSeriesHandler>();
        services.AddSingleton<IResumeSeries, ResumeSeriesHandler>();
        services.AddSingleton<ICancelSeries, CancelSeriesHandler>();
        services.AddSingleton<IGetSeries, GetSeriesHandler>();
        services.AddSingleton<IListSeries, ListSeriesHandler>();

        services.AddSingleton<ISeriesConfiguration, SeriesConfiguration>();
        services.AddSingleton<ISeriesUnitOfWorkFactory, SeriesUnitOfWorkFactory>();
        services.AddSingleton<IGetSeriesReader, SeriesReader>();
        services.AddSingleton<IListSeriesReader, SeriesReader>();

        // Also registers the context itself as a scoped service, which the migration runner and dotnet ef use.
        services.AddDbContextFactory<SimulationDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString(SimulationDbContext.ConnectionStringName),
            npgsql => npgsql
                .MigrationsAssembly("AiSandBox.Migrations")
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, SimulationDbContext.Schema)));
        return services;
    }
}
