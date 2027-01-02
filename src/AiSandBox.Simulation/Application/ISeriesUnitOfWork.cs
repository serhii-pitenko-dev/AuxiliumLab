using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// One transaction on the series, the trainings, the experiments or the presets: load, change through the domain, save once. Every method throws
/// <see cref="DatabaseLostException"/> when the database fails, also when a loaded series or training was changed by somebody
/// else before <see cref="SaveAsync"/>. After an exception the unit is only disposed. Not for several threads.
/// </summary>
internal interface ISeriesUnitOfWork : IAsyncDisposable
{
    Task<Series?> FindAsync(long id, CancellationToken cancellationToken);

    /// <summary>The series that was started with this key, null when there is none.</summary>
    Task<Series?> FindByRequestKeyAsync(string requestKey, CancellationToken cancellationToken);

    /// <summary>
    /// All series in one of the states, in the order of the queue: by position, then by id. One statement, so all of them
    /// are seen at the same moment.
    /// </summary>
    Task<IReadOnlyList<Series>> GetByStatesAsync(
        IReadOnlyCollection<SeriesState> states,
        CancellationToken cancellationToken);

    /// <summary>
    /// All series and trainings that run, are interrupted or wait. Both tables are seen at the same moment. Called before
    /// anything else.
    /// </summary>
    Task<QueueContent> GetOpenAsync(CancellationToken cancellationToken);

    /// <summary><see cref="GetOpenAsync"/>, but only those that are saved as running.</summary>
    Task<QueueContent> GetRunningAsync(CancellationToken cancellationToken);

    /// <summary>The position behind all saved series and trainings, whatever their state is.</summary>
    Task<long> GetEndOfQueueAsync(CancellationToken cancellationToken);

    /// <summary>The numbers of the episodes that have a saved result, in no particular order.</summary>
    Task<IReadOnlyList<int>> GetSavedEpisodeNumbersAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The saved ready map of a series, null when it has none.</summary>
    Task<SavedReadyMap?> FindReadyMapAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The saved recording of an episode, null when there is none.</summary>
    Task<SavedRecording?> FindRecordingAsync(long seriesId, int number, CancellationToken cancellationToken);

    /// <summary>The number of saved recordings.</summary>
    Task<int> CountRecordingsAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The series has its id after <see cref="SaveAsync"/>.</summary>
    void Add(Series series);

    /// <summary>The map of a series that is added in the same unit.</summary>
    void AddReadyMap(SavedReadyMap readyMap);

    /// <summary>Deletes the series and, with it, its ready map, all its results and all its recordings.</summary>
    void Remove(Series series);

    void AddResults(IReadOnlyCollection<SeriesEpisodeResult> results);

    /// <summary>Recordings of results that are added in the same unit.</summary>
    void AddRecordings(IReadOnlyCollection<SavedRecording> recordings);

    /// <summary>
    /// Marks all saved recordings of a series for deletion and returns how many there are. They are deleted by
    /// <see cref="SaveAsync"/>. Does not read their bodies.
    /// </summary>
    Task<int> RemoveRecordingsAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>The same for the recording of one episode. False when there is none.</summary>
    Task<bool> RemoveRecordingAsync(long seriesId, int number, CancellationToken cancellationToken);

    /// <summary>
    /// All presets. Until this unit is disposed nobody else can change them: the next unit that asks waits, a query does
    /// not. Called before anything else.
    /// </summary>
    Task<PresetList> LockPresetsAsync(CancellationToken cancellationToken);

    /// <summary>The preset has its id after <see cref="SaveAsync"/>.</summary>
    void Add(SavedPreset preset);

    void Remove(SavedPreset preset);

    Task<Training?> FindTrainingAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// The training of a model that something added in this unit will use. Until the unit is disposed nobody can delete it, also
    /// when its save is given up and committed late.
    /// </summary>
    Task<Training?> FindModelToUseAsync(long trainingId, CancellationToken cancellationToken);

    /// <summary>
    /// The training that this unit will delete. Waits for every unit that has called <see cref="FindModelToUseAsync"/> for it, so
    /// what these have added is seen afterwards.
    /// </summary>
    Task<Training?> FindTrainingToDeleteAsync(long id, CancellationToken cancellationToken);

    /// <summary>The model of a side, null when there is none.</summary>
    Task<SavedModel?> FindModelAsync(long trainingId, ActorSide side, CancellationToken cancellationToken);

    /// <summary>The training that was started with this key, null when there is none.</summary>
    Task<Training?> FindTrainingByRequestKeyAsync(string requestKey, CancellationToken cancellationToken);

    /// <summary>Whether another training than the given one has its name, ignoring case.</summary>
    Task<bool> IsNameTakenAsync(Training training, CancellationToken cancellationToken);

    /// <summary>An id for a new training. It is used up, also when nothing is saved.</summary>
    Task<long> GetNextTrainingIdAsync(CancellationToken cancellationToken);

    /// <summary>
    /// What a repeated start gets: the experiment that was started with this key, with the seed of any training that is left. Null
    /// when there is none.
    /// </summary>
    Task<StartedExperiment?> FindStartedExperimentAsync(string requestKey, CancellationToken cancellationToken);

    /// <summary>Whether another experiment has the name of this new one, ignoring case.</summary>
    Task<bool> IsNameTakenAsync(Experiment experiment, CancellationToken cancellationToken);

    /// <summary>The first of the names that a training has, ignoring case. Null when all are free.</summary>
    Task<string?> FindNameOfTrainingAsync(IReadOnlyList<string> names, CancellationToken cancellationToken);

    /// <summary>As <see cref="GetNextTrainingIdAsync"/>.</summary>
    Task<long> GetNextExperimentIdAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The experiment of a training, null when there is no such training or it was started alone. It never changes, so it needs no
    /// lock. The training is not loaded.
    /// </summary>
    Task<long?> FindExperimentIdAsync(long trainingId, CancellationToken cancellationToken);

    /// <summary>
    /// The experiment that this unit changes or deletes. Until the unit is disposed nobody else can do that: who asks waits. Called
    /// after <see cref="LockPresetsAsync"/> and before <see cref="FindTrainingToDeleteAsync"/>, in every command.
    /// </summary>
    Task<Experiment?> LockExperimentAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// The trainings of an experiment that are there now, by their ids, which is the order of the variants. They are not loaded, so
    /// a lock afterwards still gets their latest state.
    /// </summary>
    Task<IReadOnlyList<VariantState>> GetVariantsAsync(long experimentId, CancellationToken cancellationToken);

    void Add(Experiment experiment);

    /// <summary>Deletes the experiment. All its trainings must be deleted before, or in the same unit.</summary>
    void Remove(Experiment experiment);

    /// <summary>
    /// All series that were started with a model of this training on one of the sides, whatever their state is, in the order of
    /// their ids.
    /// </summary>
    Task<IReadOnlyList<Series>> GetByModelAsync(long modelId, CancellationToken cancellationToken);

    /// <summary>All trainings whose opponent plays with a model of this training, whatever their state is, by their ids.</summary>
    Task<IReadOnlyList<Training>> GetTrainingsByModelAsync(long modelId, CancellationToken cancellationToken);

    void Add(Training training);

    /// <summary>Deletes the training with its stages, its models and its points.</summary>
    void Remove(Training training);

    /// <summary>The model of a side, of a stage that is finished in the same unit.</summary>
    /// <param name="model">Of one side.</param>
    /// <param name="isFirst">False: it replaces an earlier one of the side.</param>
    void SetModel(SavedModel model, bool isFirst);

    /// <summary>New points of a training that is changed in the same unit. They are not changed by it.</summary>
    void AddPoints(IReadOnlyCollection<TrainingPoint> points);

    /// <summary>Saves all changes of this unit in one transaction. Called at most once.</summary>
    /// <exception cref="RequestKeyTakenException">
    /// Another series, training or experiment was saved with the key of the added one. Nothing was saved.
    /// </exception>
    /// <exception cref="TrainingNameTakenException">
    /// Another training was saved with the name. Nothing was saved.
    /// </exception>
    /// <exception cref="ExperimentNameRefusedException">
    /// Another experiment was saved with the name. Nothing was saved.
    /// </exception>
    /// <exception cref="PresetNameTakenException">Another preset was saved with the name. Nothing was saved.</exception>
    Task SaveAsync(CancellationToken cancellationToken);
}
