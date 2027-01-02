using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;

namespace AiSandBox.UI.Web.Api;

internal sealed class ApiClient(HttpClient http) : IApiClient
{
    private const string RequestKeyHeader = "Idempotency-Key";

    public Task<OptionsDto> GetOptionsAsync(CancellationToken cancellationToken) =>
        GetAsync<OptionsDto>("api/options", cancellationToken);

    public Task<IReadOnlyList<PresetDto>> GetPresetsAsync(CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<PresetDto>>("api/presets", cancellationToken);

    public Task<PresetDto> SavePresetAsync(SavePresetDto preset, CancellationToken cancellationToken) =>
        PostAsync<PresetDto>("api/presets", preset, cancellationToken);

    public Task DeletePresetAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/presets/{id}", body: null, cancellationToken);

    public Task<PagedListDto<TrainingSummaryDto>> GetTrainingsAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<TrainingSummaryDto>>($"api/trainings?skip={skip}&take={take}", cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetTrainingIdsAsync(CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<ListedRowDto>>("api/trainings/ids", cancellationToken);

    public Task<TrainingDto> GetTrainingAsync(long id, CancellationToken cancellationToken) =>
        GetAsync<TrainingDto>($"api/trainings/{id}", cancellationToken);

    public Task<IReadOnlyList<TrainingPointDto>> GetTrainingPointsAsync(
        long id, int after, CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<TrainingPointDto>>($"api/trainings/{id}/points?after={after}", cancellationToken);

    public Task<IReadOnlyList<ProposedStageDto>> GetProposedStagesAsync(
        ProposedStagesQueryDto query, CancellationToken cancellationToken)
    {
        (string Name, object? Value)[] values =
        [
            ("width", query.Width),
            ("height", query.Height),
            ("actorSpeed", query.ActorSpeed),
            ("learns", query.Learns),
            ("enemyWay", query.EnemyWay),
            ("enemyCount", query.EnemyCount),
            ("enemyValue", query.EnemyValue),
            ("enemySpeed", query.EnemySpeed),
            ("enemyDistance", query.EnemyDistance),
            ("blockSharePercent", query.BlockSharePercent),
        ];
        var given = values.Where(value => value.Value is not null).Select(value => FormattableString.Invariant($"{value.Name}={value.Value}"));
        return GetAsync<IReadOnlyList<ProposedStageDto>>(
            $"api/trainings/proposed-stages?{string.Join('&', given)}", cancellationToken);
    }

    public Task<TrainingStartedDto> StartTrainingAsync(
        StartTrainingDto training, string requestKey, CancellationToken cancellationToken) =>
        StartAsync<TrainingStartedDto>("api/trainings", training, requestKey, cancellationToken);

    public Task RenameTrainingAsync(long id, string? name, CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Put, $"api/trainings/{id}/name", new RenameTrainingDto { Name = name }, cancellationToken);

    public Task CancelTrainingAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/trainings/{id}", body: null, cancellationToken);

    public Task<PagedListDto<ExperimentSummaryDto>> GetExperimentsAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<ExperimentSummaryDto>>($"api/experiments?skip={skip}&take={take}", cancellationToken);

    public Task<ExperimentDto> GetExperimentAsync(long id, CancellationToken cancellationToken) =>
        GetAsync<ExperimentDto>($"api/experiments/{id}", cancellationToken);

    public Task<ExperimentStartedDto> StartExperimentAsync(
        StartExperimentDto experiment, string requestKey, CancellationToken cancellationToken) =>
        StartAsync<ExperimentStartedDto>("api/experiments", experiment, requestKey, cancellationToken);

    public Task StopExperimentAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, $"api/experiments/{id}/stop", body: null, cancellationToken);

    public Task DeleteExperimentAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/experiments/{id}", body: null, cancellationToken);

    public Task<IReadOnlyList<ModelDto>> GetModelsAsync(CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<ModelDto>>("api/models", cancellationToken);

    public Task<HealthDto> GetTrainerHealthAsync(CancellationToken cancellationToken) =>
        GetAsync<HealthDto>("api/health/trainer", cancellationToken);

    public Task<LiveRunStartedDto> StartLiveRunAsync(StartLiveRunDto liveRun, CancellationToken cancellationToken) =>
        PostAsync<LiveRunStartedDto>("api/live-runs", liveRun, cancellationToken);

    public async Task<LiveRunDto?> GetCurrentLiveRunAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/live-runs/current");
        using var response = await GetAnswerAsync(request, cancellationToken);
        return response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await ReadBodyAsync<LiveRunDto>(response, cancellationToken);
    }

    public Task<LiveRunDto> GetLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        GetAsync<LiveRunDto>($"api/live-runs/{id}", cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetLiveRunStepsAsync(
        Guid id, int from, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<ViewedStepDto>>($"api/live-runs/{id}/steps?from={from}&take={take}", cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetLiveRunActorStepsAsync(
        Guid id, StepRangeDto range, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<ViewedStepDto>>(
            $"api/live-runs/{id}/steps?{GetQuery(range)}", cancellationToken);

    public Task<ViewedMapDto> GetLiveRunStateAsync(Guid id, int step, CancellationToken cancellationToken) =>
        GetAsync<ViewedMapDto>($"api/live-runs/{id}/state?step={step}", cancellationToken);

    public Task StopLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, $"api/live-runs/{id}/stop", body: null, cancellationToken);

    public Task CancelLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/live-runs/{id}", body: null, cancellationToken);

    public Task<SeriesStartedDto> SaveLiveRunAsync(Guid id, CancellationToken cancellationToken) =>
        PostAsync<SeriesStartedDto>($"api/live-runs/{id}/save", body: null, cancellationToken);

    public Task<PagedListDto<SeriesDto>> GetSeriesListAsync(
        SeriesFilterDto filter, int skip, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<SeriesDto>>(
            $"api/series?{string.Join('&', [$"skip={skip}", $"take={take}", .. GetFilter(filter)])}", cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetSeriesIdsAsync(
        SeriesFilterDto filter, CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<ListedRowDto>>($"api/series/ids?{string.Join('&', GetFilter(filter))}", cancellationToken);

    public Task<SeriesDto> GetSeriesAsync(long id, CancellationToken cancellationToken) =>
        GetAsync<SeriesDto>($"api/series/{id}", cancellationToken);

    public Task<SeriesStartedDto> StartSeriesAsync(
        StartSeriesDto series, string requestKey, CancellationToken cancellationToken) =>
        StartAsync<SeriesStartedDto>("api/series", series, requestKey, cancellationToken);

    public Task StopSeriesAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, $"api/series/{id}/stop", body: null, cancellationToken);

    public Task StopAllSeriesAsync(CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, "api/series/stop", body: null, cancellationToken);

    public Task ResumeSeriesAsync(long id, int? threads, CancellationToken cancellationToken) =>
        SendAsync(
            HttpMethod.Post, $"api/series/{id}/resume", new ResumeSeriesDto { Threads = threads }, cancellationToken);

    public Task CancelSeriesAsync(long id, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/series/{id}", body: null, cancellationToken);

    public Task<RecordingListDto> GetRecordingsAsync(
        long seriesId, int skip, int take, CancellationToken cancellationToken) =>
        GetAsync<RecordingListDto>($"api/series/{seriesId}/recordings?skip={skip}&take={take}", cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetRecordingIdsAsync(long seriesId, CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<ListedRowDto>>($"api/series/{seriesId}/recordings/ids", cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetRecordingStepsAsync(
        long seriesId, int episode, int from, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<ViewedStepDto>>(
            $"api/series/{seriesId}/recordings/{episode}/steps?from={from}&take={take}", cancellationToken);

    public Task<PagedListDto<ViewedStepDto>> GetRecordingActorStepsAsync(
        long seriesId, int episode, StepRangeDto range, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<ViewedStepDto>>(
            $"api/series/{seriesId}/recordings/{episode}/steps?{GetQuery(range)}", cancellationToken);

    public Task<ViewedMapDto> GetRecordingStateAsync(
        long seriesId, int episode, int step, CancellationToken cancellationToken) =>
        GetAsync<ViewedMapDto>($"api/series/{seriesId}/recordings/{episode}/state?step={step}", cancellationToken);

    public Task DeleteRecordingsAsync(long seriesId, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/series/{seriesId}/recordings", body: null, cancellationToken);

    public Task DeleteRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"api/series/{seriesId}/recordings/{episode}", body: null, cancellationToken);

    public Task<SeriesComparisonDto> GetFiguresAsync(
        IReadOnlyList<long> seriesIds, CancellationToken cancellationToken) =>
        GetAsync<SeriesComparisonDto>(
            $"api/statistics?{string.Join('&', seriesIds.Select(id => $"seriesId={id}"))}", cancellationToken);

    public Task<PagedListDto<SeriesFiguresDto>> GetFiguresListAsync(
        int skip, int take, CancellationToken cancellationToken) =>
        GetAsync<PagedListDto<SeriesFiguresDto>>($"api/statistics/series?skip={skip}&take={take}", cancellationToken);

    public Task<IReadOnlyList<ListedRowDto>> GetFiguresIdsAsync(CancellationToken cancellationToken) =>
        GetAsync<IReadOnlyList<ListedRowDto>>("api/statistics/series/ids", cancellationToken);

    private static string[] GetFilter(SeriesFilterDto filter) =>
    [
        .. filter.Origin is { } origin ? [$"origin={origin}"] : Array.Empty<string>(),
        .. filter.Unfinished == true ? ["unfinished=true"] : Array.Empty<string>(),
    ];

    private static string GetQuery(StepRangeDto range)
    {
        (string Name, object? Value)[] values =
            [("from", range.From), ("before", range.Before), ("take", range.Take), ("actor", range.Actor)];
        return string.Join('&', values.Where(value => value.Value is not null)
            .Select(value => FormattableString.Invariant($"{value.Name}={value.Value}")));
    }

    private async Task<T> GetAsync<T>(string address, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        using var response = await GetAnswerAsync(request, cancellationToken);
        return await ReadBodyAsync<T>(response, cancellationToken);
    }

    private async Task<T> PostAsync<T>(string address, object? body, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, address, body);
        using var response = await GetAnswerAsync(request, cancellationToken);
        return await ReadBodyAsync<T>(response, cancellationToken);
    }

    private async Task<T> StartAsync<T>(
        string address, object body, string requestKey, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, address, body);
        request.Headers.Add(RequestKeyHeader, requestKey);
        using var response = await GetAnswerAsync(request, cancellationToken);
        return await ReadBodyAsync<T>(response, cancellationToken);
    }

    private async Task SendAsync(HttpMethod method, string address, object? body, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, address, body);
        using var response = await GetAnswerAsync(request, cancellationToken);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string address, object? body) =>
        new(method, address) { Content = body is null ? null : JsonContent.Create(body, body.GetType()) };

    /// <summary>A successful answer with its whole body.</summary>
    private async Task<HttpResponseMessage> GetAnswerAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new ApiException(ApiException.NoAnswer, innerException: exception);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await ReadProblemAsync(response, cancellationToken);
        }
    }

    private static async Task<T> ReadBodyAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(body, JsonSerializerOptions.Web, cancellationToken)
                ?? throw new JsonException("The answer is null.");
        }
        catch (JsonException exception)
        {
            // Host has done what was asked, but what it said is lost, as with a broken connection.
            throw new ApiException(ApiException.NoAnswer, innerException: exception);
        }
    }

    private static async Task<ApiException> ReadProblemAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        Problem? problem = null;
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            problem = await JsonSerializer.DeserializeAsync<Problem>(body, JsonSerializerOptions.Web, cancellationToken);
        }
        catch (JsonException)
        {
            // Not from our error handling, for example an address that does not exist.
        }

        return new ApiException(
            problem?.Code ?? ErrorCodes.Unexpected,
            (int)response.StatusCode,
            GetLogTraceId(problem?.TraceId),
            problem?.Errors?.ToDictionary(error => error.Key, IReadOnlyList<string> (error) => error.Value))
        {
            SeriesIds = problem?.SeriesIds ?? [],
            PresetNames = problem?.PresetNames ?? [],
            TrainingNames = problem?.TrainingNames ?? [],
            Variants = problem?.Variants ?? [],
            TakenExperimentName = problem is { Name: { } name, IsOfTraining: { } isOfTraining }
                ? new TakenExperimentName(name, isOfTraining)
                : null,
        };
    }

    /// <summary>
    /// <c>traceId</c> has the form <c>00-(32 characters)-(16 characters)-01</c>, the log has only the second part.
    /// </summary>
    private static string? GetLogTraceId(string? traceId) => traceId?.Split('-') is [_, { Length: 32 } id, ..] ? id : null;

    /// <summary>What the UI needs of a <c>ProblemDetails</c>.</summary>
    private sealed record Problem(
        string? Code,
        string? TraceId,
        IReadOnlyDictionary<string, string[]>? Errors,
        IReadOnlyList<long>? SeriesIds,
        IReadOnlyList<string>? PresetNames,
        IReadOnlyList<string>? TrainingNames,
        IReadOnlyList<VariantInUseDto>? Variants,
        string? Name,
        bool? IsOfTraining);
}
