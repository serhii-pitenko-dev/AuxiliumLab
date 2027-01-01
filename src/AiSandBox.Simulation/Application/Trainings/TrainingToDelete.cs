using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// A training that a command wants to delete, with everything that was started or saved with its model. The one place that says
/// what stands against a deletion and what it does for others.
/// </summary>
internal sealed class TrainingToDelete
{
    private readonly Training training;
    private readonly IReadOnlyList<Series> series;
    private readonly IReadOnlyList<Training> opponents;

    private TrainingToDelete(
        Training training, IReadOnlyList<Series> series, IReadOnlyList<Training> opponents, IReadOnlyList<string> presetNames)
    {
        this.training = training;
        this.series = series;
        this.opponents = opponents;
        PresetNames = presetNames;
        OpenSeriesIds = [.. series.Where(item => !item.HasEnded).Select(item => item.Id)];
        OpenTrainingNames = [.. opponents.Where(item => !item.HasEnded).Select(item => item.Name)];
    }

    /// <summary>The series that have not ended, by their ids.</summary>
    public IReadOnlyList<long> OpenSeriesIds { get; }

    public IReadOnlyList<string> PresetNames { get; }

    /// <summary>Of the trainings that wait or run, by their ids.</summary>
    public IReadOnlyList<string> OpenTrainingNames { get; }

    /// <summary>It cannot be deleted now.</summary>
    public bool IsInUse => OpenSeriesIds.Count > 0 || PresetNames.Count > 0 || OpenTrainingNames.Count > 0;

    /// <param name="training">
    /// Locked with <see cref="ISeriesUnitOfWork.FindTrainingToDeleteAsync"/>, for a start with its model that was given up and can
    /// still be committed. Other starts have the lock of the coordinator.
    /// </param>
    /// <param name="presets">Locked: presets are saved without the coordinator.</param>
    /// <param name="unitOfWork">Of the deletion.</param>
    /// <param name="cancellationToken">Of the deletion.</param>
    public static async Task<TrainingToDelete> FindUsersAsync(
        Training training, PresetList presets, ISeriesUnitOfWork unitOfWork, CancellationToken cancellationToken) => new(
        training,
        await unitOfWork.GetByModelAsync(training.Id, cancellationToken),
        await unitOfWork.GetTrainingsByModelAsync(training.Id, cancellationToken),
        presets.GetNamesWithModel(training.Id));

    /// <summary>What has ended with the model keeps its last name. Only when it is not in use.</summary>
    public void Delete(ISeriesUnitOfWork unitOfWork)
    {
        foreach (var ended in series)
        {
            ended.KeepModelName(training.Id, training.Name);
        }

        foreach (var ended in opponents)
        {
            ended.KeepOpponentName(training.Name);
        }

        unitOfWork.Remove(training);
    }
}
