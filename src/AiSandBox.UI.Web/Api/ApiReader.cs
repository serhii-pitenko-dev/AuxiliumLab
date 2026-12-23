using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Api;

/// <summary>
/// Every read of the UI: its time limit, its retries and the bar <em>unavailable</em>. Commands go through
/// <see cref="CommandSender"/>.
/// </summary>
internal sealed class ApiReader(ServerAvailability availability, TimeProvider time)
{
    public static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(10);

    /// <summary>For <see cref="IApiClient.GetFiguresAsync"/>.</summary>
    public static readonly TimeSpan FiguresLimit = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken) =>
        ReadAsync(read, DefaultLimit, cancellationToken);

    /// <param name="read">One call of <see cref="IApiClient"/>.</param>
    /// <param name="limit">For one try.</param>
    /// <param name="cancellationToken">Ends the read, also between two tries.</param>
    /// <exception cref="ApiException">
    /// The read was refused, or the server or the database is unavailable; the bar says that already.
    /// </exception>
    public async Task<T> ReadAsync<T>(
        Func<CancellationToken, Task<T>> read, TimeSpan limit, CancellationToken cancellationToken)
    {
        for (var retry = 0; ; retry++)
        {
            try
            {
                var answer = await TimeLimit.RunAsync(read, limit, time, cancellationToken);
                availability.ReportAvailable();
                return answer;
            }
            catch (ApiException exception) when (exception.IsUnavailable)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // While the bar is on, polling repeats the read often enough.
                if (!availability.IsAvailable || retry == RetryDelays.Length)
                {
                    availability.ReportUnavailable();
                    throw;
                }
            }

            await Task.Delay(RetryDelays[retry], time, cancellationToken);
        }
    }
}
