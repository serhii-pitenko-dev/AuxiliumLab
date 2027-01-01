using System.Collections.Concurrent;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.UnitTests.Features.Sandbox;

namespace AiSandBox.UI.Web.UnitTests;

/// <summary>
/// An API without a server. A test sets the answers of the calls it expects; every other call fails the test. The calls are
/// recorded in <see cref="Calls"/>.
/// </summary>
internal sealed class FakeApi : IApiClient
{
    private readonly ConcurrentQueue<string> calls = [];

    /// <summary>For example <c>stop 16</c>, in the order in which they came.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public Func<CancellationToken, Task<OptionsDto>>? Options { get; set; }

    public Func<CancellationToken, Task<IReadOnlyList<PresetDto>>>? Presets { get; set; }

    public Func<SavePresetDto, CancellationToken, Task<PresetDto>>? SavePreset { get; set; }

    /// <summary>Done at once by default.</summary>
    public Func<CancellationToken, Task> DeletePreset { get; set; } = _ => Task.CompletedTask;

    /// <summary>None by default.</summary>
    public Func<CancellationToken, Task<IReadOnlyList<ModelDto>>> Models { get; set; } =
        _ => Task.FromResult<IReadOnlyList<ModelDto>>([]);

    /// <summary>Skip, take.</summary>
    public Func<int, int, CancellationToken, Task<PagedListDto<TrainingSummaryDto>>>? Trainings { get; set; }

    public Func<long, CancellationToken, Task<TrainingDto>>? Training { get; set; }

    /// <summary>Of a training: its id, after which number.</summary>
    public Func<long, int, CancellationToken, Task<IReadOnlyList<TrainingPointDto>>>? Points { get; set; }

    /// <summary>The stages of 30x30 by default, whatever is asked for.</summary>
    public Func<ProposedStagesQueryDto, CancellationToken, Task<IReadOnlyList<ProposedStageDto>>> ProposedStages { get; set; } =
        (_, _) => Task.FromResult(TestData.ProposedStages);

    public Func<StartTrainingDto, string, CancellationToken, Task<TrainingStartedDto>>? StartTraining { get; set; }

    /// <summary>Rename and cancel. Done at once by default.</summary>
    public Func<CancellationToken, Task> TrainingCommand { get; set; } = _ => Task.CompletedTask;

    /// <summary>Skip, take.</summary>
    public Func<int, int, CancellationToken, Task<PagedListDto<ExperimentSummaryDto>>>? Experiments { get; set; }

    public Func<long, CancellationToken, Task<ExperimentDto>>? Experiment { get; set; }

    public Func<StartExperimentDto, string, CancellationToken, Task<ExperimentStartedDto>>? StartExperiment { get; set; }

    /// <summary>Stop and delete. Done at once by default.</summary>
    public Func<CancellationToken, Task> ExperimentCommand { get; set; } = _ => Task.CompletedTask;

    /// <summary>The trainer can be reached by default.</summary>
    public Func<CancellationToken, Task<HealthDto>> TrainerHealth { get; set; } =
        _ => Task.FromResult(new HealthDto(HealthDto.Healthy));

    public Func<long, CancellationToken, Task<SeriesDto>>? Series { get; set; }

    public Func<IReadOnlyList<long>, CancellationToken, Task<SeriesComparisonDto>>? Figures { get; set; }

    /// <summary>The filter, skip, take.</summary>
    public Func<SeriesFilterDto, int, int, CancellationToken, Task<PagedListDto<SeriesDto>>>? SeriesList { get; set; }

    /// <summary>Of the completed series: skip, take.</summary>
    public Func<int, int, CancellationToken, Task<PagedListDto<SeriesFiguresDto>>>? FiguresList { get; set; }

    public Func<StartSeriesDto, string, CancellationToken, Task<SeriesStartedDto>>? StartSeries { get; set; }

    /// <summary>Stop, stop all, resume and cancel. Done at once by default.</summary>
    public Func<CancellationToken, Task> SeriesCommand { get; set; } = _ => Task.CompletedTask;

    /// <summary>None by default.</summary>
    public Func<CancellationToken, Task<LiveRunDto?>> CurrentLiveRun { get; set; } = _ => Task.FromResult<LiveRunDto?>(null);

    public Func<StartLiveRunDto, CancellationToken, Task<LiveRunStartedDto>>? StartLiveRun { get; set; }

    public Func<Guid, CancellationToken, Task<LiveRunDto>>? LiveRun { get; set; }

    /// <summary>Stop. Done at once by default.</summary>
    public Func<CancellationToken, Task> StopLiveRun { get; set; } = _ => Task.CompletedTask;

    /// <summary>Done at once by default.</summary>
    public Func<CancellationToken, Task> CancelLiveRun { get; set; } = _ => Task.CompletedTask;

    public Func<Guid, CancellationToken, Task<SeriesStartedDto>>? SaveLiveRun { get; set; }

    public Func<long, int, int, CancellationToken, Task<RecordingListDto>>? Recordings { get; set; }

    /// <summary>Done at once by default.</summary>
    public Func<CancellationToken, Task> DeleteRecordings { get; set; } = _ => Task.CompletedTask;

    /// <summary>Of one episode. Done at once by default.</summary>
    public Func<CancellationToken, Task> DeleteRecording { get; set; } = _ => Task.CompletedTask;

    /// <summary>Of the trainings. By default those of the list.</summary>
    public Func<CancellationToken, Task<IReadOnlyList<ListedRowDto>>>? TrainingIds { get; set; }

    /// <summary>Of the series with the filter. By default those of the list.</summary>
    public Func<SeriesFilterDto, CancellationToken, Task<IReadOnlyList<ListedRowDto>>>? SeriesIds { get; set; }

    /// <summary>Of the completed series. By default those of the list.</summary>
    public Func<CancellationToken, Task<IReadOnlyList<ListedRowDto>>>? FiguresIds { get; set; }

    /// <summary>Of the recordings of a series. By default those of the list.</summary>
    public Func<long, CancellationToken, Task<IReadOnlyList<ListedRowDto>>>? RecordingIds { get; set; }

    /// <summary>Of a live run or a recording: from, take.</summary>
    public Func<int, int, CancellationToken, Task<PagedListDto<ViewedStepDto>>>? Steps { get; set; }

    /// <summary>The steps of one actor, of a live run or a recording.</summary>
    public Func<StepRangeDto, CancellationToken, Task<PagedListDto<ViewedStepDto>>>? ActorSteps { get; set; }

    /// <summary>Of a live run or a recording, after a step.</summary>
    public Func<int, CancellationToken, Task<ViewedMapDto>>? Map { get; set; }

    public Task<OptionsDto> GetOptionsAsync(CancellationToken cancellationToken) =>
        Record("options", Options)(cancellationToken);

    /// <summary>For example <c>list Series 0 20</c> or <c>list LiveRun unfinished 0 1</c>.</summary>
    public Task<PagedListDto<SeriesDto>> GetSeriesListAsync(
        SeriesFilterDto filter, int skip, int take, CancellationToken cancellationToken)
    {
        string?[] parts = ["list", filter.Origin, filter.Unfinished == true ? "unfinished" : null, $"{skip} {take}"];
        return Record(string.Join(' ', parts.OfType<string>()), SeriesList)(filter, skip, take, cancellationToken);
    }

    public Task<SeriesStartedDto> StartSeriesAsync(
        StartSeriesDto series, string requestKey, CancellationToken cancellationToken) =>
        Record($"start {requestKey}", StartSeries)(series, requestKey, cancellationToken);

    public Task StopSeriesAsync(long id, CancellationToken cancellationToken) =>
        Record($"stop {id}", SeriesCommand)(cancellationToken);

    public Task StopAllSeriesAsync(CancellationToken cancellationToken) =>
        Record("stop all", SeriesCommand)(cancellationToken);

    public Task ResumeSeriesAsync(long id, int? threads, CancellationToken cancellationToken) =>
        Record(threads is null ? $"resume {id}" : $"resume {id} {threads}", SeriesCommand)(cancellationToken);

    public Task CancelSeriesAsync(long id, CancellationToken cancellationToken) =>
        Record($"cancel {id}", SeriesCommand)(cancellationToken);

    public Task<IReadOnlyList<PresetDto>> GetPresetsAsync(CancellationToken cancellationToken) =>
        Record("presets", Presets)(cancellationToken);

    public Task<PresetDto> SavePresetAsync(SavePresetDto preset, CancellationToken cancellationToken) =>
        Record($"save preset {preset.Name}", SavePreset)(preset, cancellationToken);

    public Task DeletePresetAsync(long id, CancellationToken cancellationToken) =>
        Record($"delete preset {id}", DeletePreset)(cancellationToken);

    public Task<PagedListDto<TrainingSummaryDto>> GetTrainingsAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        Record($"trainings {skip} {take}", Trainings)(skip, take, cancellationToken);

    public Task<TrainingDto> GetTrainingAsync(long id, CancellationToken cancellationToken) =>
        Record($"training {id}", Training)(id, cancellationToken);

    public Task<IReadOnlyList<TrainingPointDto>> GetTrainingPointsAsync(
        long id, int after, CancellationToken cancellationToken) =>
        Record($"points {id} after {after}", Points)(id, after, cancellationToken);

    /// <summary>For example <c>propose 30x30 3</c>, with enemies <c>propose 30x30 3 Hero, 2 enemies, speed 2, distance 5</c>.</summary>
    public Task<IReadOnlyList<ProposedStageDto>> GetProposedStagesAsync(
        ProposedStagesQueryDto query, CancellationToken cancellationToken)
    {
        var amount = query.EnemyWay is null ? $"{query.EnemyCount}" : $"{query.EnemyWay} {query.EnemyValue}";
        var enemies = (query.EnemyValue ?? query.EnemyCount) > 0
            ? $" {query.Learns}, {amount} enemies, speed {query.EnemySpeed}, distance {query.EnemyDistance}"
            : "";
        return Record($"propose {query.Width}x{query.Height} {query.ActorSpeed}{enemies}", ProposedStages)(
            query, cancellationToken);
    }

    public Task<TrainingStartedDto> StartTrainingAsync(
        StartTrainingDto training, string requestKey, CancellationToken cancellationToken) =>
        Record($"start training {requestKey}", StartTraining)(training, requestKey, cancellationToken);

    public Task RenameTrainingAsync(long id, string? name, CancellationToken cancellationToken) =>
        Record($"rename training {id} {name}", TrainingCommand)(cancellationToken);

    public Task CancelTrainingAsync(long id, CancellationToken cancellationToken) =>
        Record($"cancel training {id}", TrainingCommand)(cancellationToken);

    public Task<PagedListDto<ExperimentSummaryDto>> GetExperimentsAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        Record($"experiments {skip} {take}", Experiments)(skip, take, cancellationToken);

    public Task<ExperimentDto> GetExperimentAsync(long id, CancellationToken cancellationToken) =>
        Record($"experiment {id}", Experiment)(id, cancellationToken);

    public Task<ExperimentStartedDto> StartExperimentAsync(
        StartExperimentDto experiment, string requestKey, CancellationToken cancellationToken) =>
        Record($"start experiment {requestKey}", StartExperiment)(experiment, requestKey, cancellationToken);

    public Task StopExperimentAsync(long id, CancellationToken cancellationToken) =>
        Record($"stop experiment {id}", ExperimentCommand)(cancellationToken);

    public Task DeleteExperimentAsync(long id, CancellationToken cancellationToken) =>
        Record($"delete experiment {id}", ExperimentCommand)(cancellationToken);

    public Task<IReadOnlyList<ModelDto>> GetModelsAsync(CancellationToken cancellationToken) =>
        Record("models", Models)(cancellationToken);

    public Task<HealthDto> GetTrainerHealthAsync(CancellationToken cancellationToken) =>
        Record("trainer", TrainerHealth)(cancellationToken);

    public Task<LiveRunStartedDto> StartLiveRunAsync(StartLiveRunDto liveRun, CancellationToken cancellationToken) =>
        Record("start live run", StartLiveRun)(liveRun, cancellationToken);

    public Task<LiveRunDto?> GetCurrentLiveRunAsync(CancellationToken cancellationToken) =>
        Record("current live run", CurrentLiveRun)(cancellationToken);

    public Task<LiveRunDto> GetLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        Record("live run", LiveRun)(id, cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetLiveRunStepsAsync(
        Guid id, int from, int take, CancellationToken cancellationToken) =>
        Record($"steps {from} {take}", Steps)(from, take, cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetLiveRunActorStepsAsync(
        Guid id, StepRangeDto range, CancellationToken cancellationToken) =>
        Record(TestEpisode.GetCall(range), ActorSteps)(range, cancellationToken);

    public Task<ViewedMapDto> GetLiveRunStateAsync(Guid id, int step, CancellationToken cancellationToken) =>
        Record($"map {step}", Map)(step, cancellationToken);

    public Task StopLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        Record("stop live run", StopLiveRun)(cancellationToken);

    public Task CancelLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        Record("cancel live run", CancelLiveRun)(cancellationToken);

    public Task<SeriesStartedDto> SaveLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        Record("save live run", SaveLiveRun)(id, cancellationToken);

    public Task<SeriesDto> GetSeriesAsync(long id, CancellationToken cancellationToken) =>
        Record($"series {id}", Series)(id, cancellationToken);

    public Task<RecordingListDto> GetRecordingsAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken) =>
        Record($"recordings {seriesId} {skip} {take}", Recordings)(seriesId, skip, take, cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetRecordingStepsAsync(
        long seriesId, int episode, int from, int take, CancellationToken cancellationToken) =>
        Record($"steps {from} {take}", Steps)(from, take, cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetRecordingActorStepsAsync(
        long seriesId, int episode, StepRangeDto range, CancellationToken cancellationToken) =>
        Record(TestEpisode.GetCall(range), ActorSteps)(range, cancellationToken);

    public Task<ViewedMapDto> GetRecordingStateAsync(
        long seriesId, int episode, int step, CancellationToken cancellationToken) =>
        Record($"map {step}", Map)(step, cancellationToken);

    public Task DeleteRecordingsAsync(long seriesId, CancellationToken cancellationToken) =>
        Record($"delete recordings {seriesId}", DeleteRecordings)(cancellationToken);

    public Task DeleteRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken) =>
        Record($"delete recording {seriesId} {episode}", DeleteRecording)(cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetTrainingIdsAsync(CancellationToken cancellationToken) =>
        Record("training ids", TrainingIds ?? (async token =>
            [.. (await Trainings!(0, int.MaxValue, token)).Items.Select(ListedRows.Of)]))(cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetSeriesIdsAsync(SeriesFilterDto filter, CancellationToken cancellationToken) =>
        Record($"ids {filter.Origin}", SeriesIds ?? (async (asked, token) =>
            [.. (await SeriesList!(asked, 0, int.MaxValue, token)).Items.Select(ListedRows.Of)]))(filter, cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetFiguresIdsAsync(CancellationToken cancellationToken) =>
        Record("figures ids", FiguresIds ?? (async token =>
            [.. (await FiguresList!(0, int.MaxValue, token)).Items.Select(item => ListedRows.Of(item.Series))]))(
            cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetRecordingIdsAsync(long seriesId, CancellationToken cancellationToken) =>
        Record($"recording ids {seriesId}", RecordingIds ?? (async (id, token) =>
            [.. (await Recordings!(id, 0, int.MaxValue, token)).Items.Select(ListedRows.Of)]))(seriesId, cancellationToken);

    public Task<SeriesComparisonDto> GetFiguresAsync(
        IReadOnlyList<long> seriesIds, CancellationToken cancellationToken) =>
        Record($"figures {string.Join(' ', seriesIds)}", Figures)(seriesIds, cancellationToken);

    public Task<PagedListDto<SeriesFiguresDto>> GetFiguresListAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        Record($"figures list {skip} {take}", FiguresList)(skip, take, cancellationToken);

    private T Record<T>(string call, T? answer)
        where T : Delegate
    {
        calls.Enqueue(call);
        return answer ?? throw new NotSupportedException($"The test has no answer for: {call}");
    }
}
