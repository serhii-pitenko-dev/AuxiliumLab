using AiSandBox.Simulation.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SeriesUnitOfWorkFactory(
    IDbContextFactory<SimulationDbContext> contexts,
    IConfiguration configuration) : ISeriesUnitOfWorkFactory
{
    public ISeriesUnitOfWork Create()
    {
        // Before EF Core sees it: its exception for a malformed one could contain a part of the value.
        DatabaseErrors.CheckConnectionString(configuration.GetConnectionString(SimulationDbContext.ConnectionStringName));
        return new SeriesUnitOfWork(contexts.CreateDbContext());
    }
}
