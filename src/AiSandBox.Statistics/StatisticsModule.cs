using AiSandBox.Statistics.Application.Queries.CompareSeries;
using AiSandBox.Statistics.Application.Queries.ListFiguresIds;
using AiSandBox.Statistics.Application.Queries.ListSeriesFigures;
using AiSandBox.Statistics.Contracts;
using AiSandBox.Statistics.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Statistics;

public static class StatisticsModule
{
    /// <summary>The caller also registers Simulation, unless it needs only the database.</summary>
    public static IServiceCollection AddStatistics(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ICompareSeries, CompareSeriesHandler>();
        services.AddSingleton<IListSeriesFigures, ListSeriesFiguresHandler>();
        services.AddSingleton<IListFiguresIds, ListFiguresIdsHandler>();

        services.AddDbContext<StatisticsDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("AiSandBox"),
            npgsql => npgsql
                .MigrationsAssembly("AiSandBox.Migrations")
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, StatisticsDbContext.Schema)));
        return services;
    }
}
