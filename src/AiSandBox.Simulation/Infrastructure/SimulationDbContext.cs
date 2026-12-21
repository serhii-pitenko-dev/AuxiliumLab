using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SimulationDbContext(DbContextOptions<SimulationDbContext> options) : DbContext(options)
{
    internal const string Schema = "simulation";

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}
