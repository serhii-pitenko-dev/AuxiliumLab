using AiSandBox.Statistics.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Statistics;

public static class StatisticsModule
{
    public static IServiceCollection AddStatistics(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<StatisticsDbContext>(options => options.UseNpgsql(
            configuration.GetConnectionString("AiSandBox"),
            npgsql => npgsql
                .MigrationsAssembly("AiSandBox.Migrations")
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, StatisticsDbContext.Schema)));
        return services;
    }
}
