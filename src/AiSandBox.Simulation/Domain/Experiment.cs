using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Trainings that were started together and differ only in the settings that vary. It never changes. The trainings know their
/// experiment and their number in it; the values, the stages and the seed are only there. It is deleted with its last training.
/// </summary>
internal sealed class Experiment
{
    /// <summary>For EF Core.</summary>
    private Experiment()
    {
    }

    /// <summary>Taken from the database before the experiment is saved, because the name has it.</summary>
    public long Id { get; private set; }

    /// <summary>Unique. Null when the start had none.</summary>
    public string? RequestKey { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Unique. Equal for names that differ only in case.</summary>
    public string NormalizedName { get; private set; } = null!;

    /// <summary>The number of variants at the start. Some can be deleted by now.</summary>
    public int VariantCount { get; private set; }

    /// <summary>In the order of the start.</summary>
    public IReadOnlyList<VaryingSetting> VaryingSettings { get; private set; } = [];

    public DateTimeOffset Created { get; private set; }

    /// <param name="id">Of the new experiment.</param>
    /// <param name="command">What was asked for.</param>
    /// <param name="valid">The result of its check.</param>
    /// <param name="now">The time of the start.</param>
    /// <exception cref="InvalidEpisodeSetupException">The name or the length of the request key is not valid.</exception>
    public static Experiment Create(long id, StartExperimentCommand command, ValidExperiment valid, DateTimeOffset now)
    {
        CheckNameAndKey(command);
        var name = command.Name
            ?? TrainingName.CreateForExperiment(valid.Settings[0], valid.Stages, command.VaryingSettings, id);
        return new Experiment
        {
            Id = id,
            RequestKey = command.RequestKey,
            Name = name,
            NormalizedName = UserGivenName.Normalize(name),
            VariantCount = valid.Settings.Count,
            VaryingSettings = [.. command.VaryingSettings],
            Created = now,
        };
    }

    /// <exception cref="InvalidEpisodeSetupException">The name or the length of the request key is not valid.</exception>
    public static void CheckNameAndKey(StartExperimentCommand command)
    {
        if (command.Name is { } name)
        {
            UserGivenName.Check(
                name,
                nameof(StartExperimentCommand.Name),
                "experiment",
                ExperimentLimits.MinNameLength,
                ExperimentLimits.MaxNameLength);
        }

        if (command.RequestKey is { } key)
        {
            EpisodeSetupValidator.CheckLimits(
                nameof(StartExperimentCommand.RequestKey),
                key.Length,
                TrainingLimits.MinRequestKeyLength,
                TrainingLimits.MaxRequestKeyLength);
        }
    }

    /// <summary>The name that the training of a variant gets at the start.</summary>
    /// <param name="variant">From 1.</param>
    public string GetNameOfVariant(int variant) => FormattableString.Invariant($"{Name} v{variant}");
}
