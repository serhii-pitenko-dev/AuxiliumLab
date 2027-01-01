using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>
/// Every command of the UI. A command is sent once, because its outcome can be unknown when the answer is lost. Leaving the
/// page does not end it. Only a <see cref="RepeatableStart"/> is repeated: it has a request key.
/// </summary>
internal sealed class CommandSender(IApiClient api, TimeProvider time)
{
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan[] StartRetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    /// <exception cref="ApiException">
    /// The command was refused, or its outcome is unknown (<see cref="ApiException.IsUnconfirmed"/>).
    /// </exception>
    public Task<T> SendAsync<T>(Func<CancellationToken, Task<T>> command) =>
        TimeLimit.RunAsync(command, Limit, time, CancellationToken.None);

    /// <inheritdoc cref="SendAsync{T}"/>
    public Task SendAsync(Func<CancellationToken, Task> command) =>
        SendAsync(async cancellationToken =>
        {
            await command(cancellationToken);
            return true;
        });

    /// <summary>
    /// Sends a start up to four times. Can be called again with the same object after an unknown outcome.
    /// </summary>
    /// <exception cref="ApiException">
    /// The start was refused, or its outcome is unknown (<see cref="ApiException.IsUnconfirmed"/>). It is also unknown when
    /// only an earlier try with the same key left it open.
    /// </exception>
    public Task<SeriesStartedDto> StartSeriesAsync(SeriesStart start) =>
        StartAsync(start, token => api.StartSeriesAsync(start.Series, start.RequestKey, token));

    /// <inheritdoc cref="StartSeriesAsync"/>
    public Task<TrainingStartedDto> StartTrainingAsync(TrainingStart start) =>
        StartAsync(start, token => api.StartTrainingAsync(start.Training, start.RequestKey, token));

    /// <inheritdoc cref="StartSeriesAsync"/>
    public Task<ExperimentStartedDto> StartExperimentAsync(ExperimentStart start) =>
        StartAsync(start, token => api.StartExperimentAsync(start.Experiment, start.RequestKey, token));

    private async Task<T> StartAsync<T>(RepeatableStart start, Func<CancellationToken, Task<T>> send)
    {
        for (var retry = 0; ; retry++)
        {
            try
            {
                var started = await SendAsync(send);
                start.Unconfirmed = null;
                return started;
            }
            catch (ApiException exception)
            {
                if (exception.IsUnconfirmed)
                {
                    start.Unconfirmed ??= exception;
                }

                if (!exception.IsUnavailable || retry == StartRetryDelays.Length)
                {
                    if (start.Unconfirmed is { } unconfirmed)
                    {
                        throw unconfirmed;
                    }

                    throw;
                }
            }

            await Task.Delay(StartRetryDelays[retry], time);
        }
    }
}
