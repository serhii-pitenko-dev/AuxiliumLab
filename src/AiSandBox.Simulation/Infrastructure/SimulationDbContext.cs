using AiSandBox.Simulation.Domain;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class SimulationDbContext(DbContextOptions<SimulationDbContext> options) : DbContext(options)
{
    internal const string Schema = "simulation";
    internal const string ConnectionStringName = "AiSandBox";

    public DbSet<Series> Series => Set<Series>();

    public DbSet<SeriesEpisodeResult> EpisodeResults => Set<SeriesEpisodeResult>();

    public DbSet<SavedReadyMap> ReadyMaps => Set<SavedReadyMap>();

    public DbSet<SavedRecording> Recordings => Set<SavedRecording>();

    public DbSet<SavedPreset> Presets => Set<SavedPreset>();

    public DbSet<Experiment> Experiments => Set<Experiment>();

    public DbSet<Training> Trainings => Set<Training>();

    public DbSet<SavedModel> Models => Set<SavedModel>();

    public DbSet<TrainingPoint> TrainingPoints => Set<TrainingPoint>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new SeriesMapping());
        modelBuilder.ApplyConfiguration(new SeriesEpisodeResultMapping());
        modelBuilder.ApplyConfiguration(new SavedReadyMapMapping());
        modelBuilder.ApplyConfiguration(new SavedRecordingMapping());
        modelBuilder.ApplyConfiguration(new SavedPresetMapping());
        modelBuilder.ApplyConfiguration(new ExperimentMapping());
        modelBuilder.ApplyConfiguration(new TrainingMapping());
        modelBuilder.ApplyConfiguration(new TrainingStageMapping());
        modelBuilder.ApplyConfiguration(new SavedModelMapping());
        modelBuilder.ApplyConfiguration(new TrainingPointMapping());
    }
}
