using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>
/// The API of Host. A call is one request: time limits and retries are in <see cref="ApiReader"/> and
/// <see cref="CommandSender"/>, through which pages use it. Every failure is an <see cref="ApiException"/>, except an
/// <see cref="OperationCanceledException"/> after the token was cancelled, which every call obeys.
/// </summary>
internal interface IApiClient
{
    // Options and presets

    Task<OptionsDto> GetOptionsAsync(CancellationToken cancellationToken);

    /// <summary>All, by name.</summary>
    Task<IReadOnlyList<PresetDto>> GetPresetsAsync(CancellationToken cancellationToken);

    Task<PresetDto> SavePresetAsync(SavePresetDto preset, CancellationToken cancellationToken);

    Task DeletePresetAsync(long id, CancellationToken cancellationToken);

    // Trainings and models

    /// <summary>Highest id first.</summary>
    Task<PagedListDto<TrainingSummaryDto>> GetTrainingsAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>All of the list at one moment, highest id first.</summary>
    Task<IReadOnlyList<ListedRowDto>> GetTrainingIdsAsync(CancellationToken cancellationToken);

    Task<TrainingDto> GetTrainingAsync(long id, CancellationToken cancellationToken);

    /// <summary>The points of a training for the charts, in their order. Empty when it has none.</summary>
    /// <param name="id">Of the training.</param>
    /// <param name="after">Only points with a higher number. 0: all.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<IReadOnlyList<TrainingPointDto>> GetTrainingPointsAsync(long id, int after, CancellationToken cancellationToken);

    /// <summary>The stages that Host proposes for a new training. Needs no database.</summary>
    Task<IReadOnlyList<ProposedStageDto>> GetProposedStagesAsync(
        ProposedStagesQueryDto query, CancellationToken cancellationToken);

    /// <param name="training">The new training.</param>
    /// <param name="requestKey">As for <see cref="StartSeriesAsync"/>.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<TrainingStartedDto> StartTrainingAsync(
        StartTrainingDto training, string requestKey, CancellationToken cancellationToken);

    Task RenameTrainingAsync(long id, string? name, CancellationToken cancellationToken);

    /// <summary>Deletes the training with its model. The answer comes when a running one has ended.</summary>
    Task CancelTrainingAsync(long id, CancellationToken cancellationToken);

    /// <summary>The newest first.</summary>
    Task<PagedListDto<ExperimentSummaryDto>> GetExperimentsAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>The experiment with all its trainings at one moment.</summary>
    Task<ExperimentDto> GetExperimentAsync(long id, CancellationToken cancellationToken);

    /// <param name="experiment">The new experiment.</param>
    /// <param name="requestKey">As for <see cref="StartSeriesAsync"/>, but among the experiments.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<ExperimentStartedDto> StartExperimentAsync(
        StartExperimentDto experiment, string requestKey, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the trainings that wait or run and keeps those that have ended. The answer comes when a running one has ended.
    /// </summary>
    Task StopExperimentAsync(long id, CancellationToken cancellationToken);

    /// <summary>Deletes the experiment with all its trainings and models. The answer comes when a running one has ended.</summary>
    Task DeleteExperimentAsync(long id, CancellationToken cancellationToken);

    /// <summary>All that can be chosen as a brain, highest id first.</summary>
    Task<IReadOnlyList<ModelDto>> GetModelsAsync(CancellationToken cancellationToken);

    /// <summary>Whether Host can reach the trainer. Needs no database.</summary>
    Task<HealthDto> GetTrainerHealthAsync(CancellationToken cancellationToken);

    // Live run

    Task<LiveRunStartedDto> StartLiveRunAsync(StartLiveRunDto liveRun, CancellationToken cancellationToken);

    /// <summary>Null when Host keeps none.</summary>
    Task<LiveRunDto?> GetCurrentLiveRunAsync(CancellationToken cancellationToken);

    Task<LiveRunDto> GetLiveRunAsync(Guid id, CancellationToken cancellationToken);

    /// <param name="id">Of the live run.</param>
    /// <param name="from">The number of the first step, at least 1.</param>
    /// <param name="take">1 to 100.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<PagedListDto<ViewedStepDto>> GetLiveRunStepsAsync(
        Guid id, int from, int take, CancellationToken cancellationToken);

    /// <summary>Steps of one actor. They keep their numbers, and the total is that of all actors.</summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="range">Which ones, with <see cref="StepRangeDto.Actor"/>.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<PagedListDto<ViewedStepDto>> GetLiveRunActorStepsAsync(
        Guid id, StepRangeDto range, CancellationToken cancellationToken);

    /// <summary>The map after a step, 0 for the initial state.</summary>
    Task<ViewedMapDto> GetLiveRunStateAsync(Guid id, int step, CancellationToken cancellationToken);

    Task StopLiveRunAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Ends it when it is running, and Host forgets it.</summary>
    Task CancelLiveRunAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The series of this live run, a new one or that of an earlier save.</summary>
    Task<SeriesStartedDto> SaveLiveRunAsync(Guid id, CancellationToken cancellationToken);

    // Series

    /// <summary>Highest id first.</summary>
    Task<PagedListDto<SeriesDto>> GetSeriesListAsync(
        SeriesFilterDto filter, int skip, int take, CancellationToken cancellationToken);

    /// <summary>All of the list with this filter at one moment, highest id first.</summary>
    Task<IReadOnlyList<ListedRowDto>> GetSeriesIdsAsync(SeriesFilterDto filter, CancellationToken cancellationToken);

    Task<SeriesDto> GetSeriesAsync(long id, CancellationToken cancellationToken);

    /// <param name="series">The new series.</param>
    /// <param name="requestKey">
    /// 1 to 100 letters, digits and hyphens. When a series already has it, that series is the answer.
    /// </param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task<SeriesStartedDto> StartSeriesAsync(
        StartSeriesDto series, string requestKey, CancellationToken cancellationToken);

    Task StopSeriesAsync(long id, CancellationToken cancellationToken);

    Task StopAllSeriesAsync(CancellationToken cancellationToken);

    /// <param name="id">Of the series.</param>
    /// <param name="threads">Null: the series keeps its number.</param>
    /// <param name="cancellationToken">Ends the request.</param>
    Task ResumeSeriesAsync(long id, int? threads, CancellationToken cancellationToken);

    /// <summary>Deletes the series with its results and recordings.</summary>
    Task CancelSeriesAsync(long id, CancellationToken cancellationToken);

    // Recordings

    Task<RecordingListDto> GetRecordingsAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken);

    /// <summary>All of the series at one moment, by episode number, which is their id.</summary>
    Task<IReadOnlyList<ListedRowDto>> GetRecordingIdsAsync(long seriesId, CancellationToken cancellationToken);

    /// <inheritdoc cref="GetLiveRunStepsAsync"/>
    Task<PagedListDto<ViewedStepDto>> GetRecordingStepsAsync(
        long seriesId, int episode, int from, int take, CancellationToken cancellationToken);

    /// <inheritdoc cref="GetLiveRunActorStepsAsync"/>
    Task<PagedListDto<ViewedStepDto>> GetRecordingActorStepsAsync(
        long seriesId, int episode, StepRangeDto range, CancellationToken cancellationToken);

    /// <inheritdoc cref="GetLiveRunStateAsync"/>
    Task<ViewedMapDto> GetRecordingStateAsync(long seriesId, int episode, int step, CancellationToken cancellationToken);

    /// <summary>All of the series.</summary>
    Task DeleteRecordingsAsync(long seriesId, CancellationToken cancellationToken);

    /// <summary>That of one episode.</summary>
    Task DeleteRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken);

    // Statistics

    /// <summary>
    /// The figures of 1 to 30 different series, in the order of the ids. Read it with <see cref="ApiReader.FiguresLimit"/>.
    /// </summary>
    Task<SeriesComparisonDto> GetFiguresAsync(IReadOnlyList<long> seriesIds, CancellationToken cancellationToken);

    /// <summary>
    /// The completed series with their figures, highest id first. Read it with <see cref="ApiReader.FiguresLimit"/>.
    /// </summary>
    Task<PagedListDto<SeriesFiguresDto>> GetFiguresListAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>All completed series at one moment, without figures, highest id first.</summary>
    Task<IReadOnlyList<ListedRowDto>> GetFiguresIdsAsync(CancellationToken cancellationToken);
}
