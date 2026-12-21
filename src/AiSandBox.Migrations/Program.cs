using System.Data.Common;
using AiSandBox.Simulation;
using AiSandBox.Simulation.Infrastructure;
using AiSandBox.Statistics;
using AiSandBox.Statistics.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

// Empty builder: no appsettings.json from the current directory, no console logging of driver errors.
var builder = Host.CreateEmptyApplicationBuilder(settings: null);
builder.Configuration.AddUserSecrets<Program>().AddEnvironmentVariables();
builder.Services
    .AddSimulation(builder.Configuration)
    .AddStatistics(builder.Configuration);

// dotnet ef runs this file up to here and takes the contexts from the host, so nothing above needs a database.
using var host = builder.Build();

if (!IsUsable(builder.Configuration.GetConnectionString("AiSandBox")))
{
    // Fixed text: the driver's exception can contain a part of the value.
    await Console.Error.WriteLineAsync(
        "Connection string ConnectionStrings:AiSandBox is missing or malformed. For the local database run engineering/setup-local-db.ps1.");
    return 1;
}

return await MigrateAsync<SimulationDbContext>("Simulation")
    && await MigrateAsync<StatisticsDbContext>("Statistics")
        ? 0
        : 1;

static bool IsUsable(string? connectionString)
{
    // NpgsqlConnection accepts an empty string and fails only when it opens.
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return false;
    }

    try
    {
        // Parses and validates the string (a missing host too); does not connect.
        using var connection = new NpgsqlConnection(connectionString);
        return true;
    }
    catch (ArgumentException)
    {
        return false;
    }
}

async Task<bool> MigrateAsync<TContext>(string name)
    where TContext : DbContext
{
    try
    {
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<TContext>().Database;
        var pending = (await database.GetPendingMigrationsAsync()).Count();
        await database.MigrateAsync();
        Console.WriteLine($"{name}: {pending} migration(s) applied.");
        return true;
    }
    catch (Exception exception)
    {
        await Console.Error.WriteLineAsync($"{name}: migration failed. {DescribeReason(exception)}");
        return false;
    }
}

// EF Core wraps connection errors in a general message; the driver's own message names the cause.
static string DescribeReason(Exception exception)
{
    for (var current = exception; current is not null; current = current.InnerException)
    {
        if (current is DbException)
        {
            return current.Message;
        }
    }

    return exception.Message;
}
