using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>Opens the database for a query. Every access throws <see cref="Contracts.DatabaseLostException"/> when it fails.</summary>
internal sealed class DatabaseReader(IDbContextFactory<SimulationDbContext> contexts, IConfiguration configuration)
{
    /// <summary>All statements see the database as it was at the first one.</summary>
    public Task<T> ReadSnapshotAsync<T>(
        Func<SimulationDbContext, Task<T>> read, CancellationToken cancellationToken) =>
        ReadAsync(async context =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, cancellationToken);
            return await read(context);
        });

    public Task<T> ReadAsync<T>(Func<SimulationDbContext, Task<T>> read) => DatabaseErrors.GuardAsync(async () =>
    {
        // Before EF Core sees it: its exception for a malformed one could contain a part of the value.
        DatabaseErrors.CheckConnectionString(configuration.GetConnectionString(SimulationDbContext.ConnectionStringName));
        await using var context = contexts.CreateDbContext();
        context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await read(context);
    });
}
