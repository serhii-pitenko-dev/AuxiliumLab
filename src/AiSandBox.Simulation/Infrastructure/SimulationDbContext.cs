using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SimulationDbContext(DbContextOptions<SimulationDbContext> options) : DbContext(options)
{
    internal const string Schema = "simulation";
    internal const string ConnectionStringName = "AiSandBox";

    public DbSet<Series> Series => Set<Series>();

    public DbSet<SeriesEpisodeResult> EpisodeResults => Set<SeriesEpisodeResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new SeriesMapping());
        modelBuilder.ApplyConfiguration(new SeriesEpisodeResultMapping());
    }
}
