using AiSandBox.UI.Web.Api;
using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// The base of a page or dialog that shows something from the API. It reads while it is open; when it is closed, its reads end
/// without a message.
/// </summary>
public abstract class PollingComponent : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource closing = new();
    private readonly List<Poller> pollers = [];

    [Inject]
    private protected IApiClient Api { get; set; } = null!;

    [Inject]
    private protected ApiReader Reader { get; set; } = null!;

    [Inject]
    private protected CommandSender Commands { get; set; } = null!;

    [Inject]
    private protected Notifications Notifications { get; set; } = null!;

    [Inject]
    private protected TimeProvider Time { get; set; } = null!;

    /// <summary>For reads that are not polled. Never for a command, which goes on when the page is left.</summary>
    protected CancellationToken Closing => closing.Token;

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        foreach (var poller in pollers)
        {
            poller.Dispose();
        }

        closing.Cancel();
        closing.Dispose();
    }

    /// <summary>Begins to read now, and again 5 seconds after the end of every read. Call it in OnInitialized.</summary>
    /// <param name="read">One call of <see cref="IApiClient"/>, with what the page shows at that moment.</param>
    /// <param name="show">Takes the answer. The component is rendered afterwards.</param>
    /// <param name="handle">
    /// Returns true when the page deals with a failure itself, for example with a 404. Otherwise it becomes a notification.
    /// </param>
    /// <param name="limit">For one try, <see cref="ApiReader.DefaultLimit"/> by default.</param>
    /// <param name="untilSuccess">
    /// For what does not change by itself: read again only after a failure and on <see cref="Poller.ReadNow"/>.
    /// </param>
    /// <param name="needsDatabase">False when Host can answer without the database; see <see cref="ApiReader"/>.</param>
    private protected Poller Poll<T>(
        Func<CancellationToken, Task<T>> read,
        Action<T> show,
        Func<ApiException, bool>? handle = null,
        TimeSpan? limit = null,
        bool untilSuccess = false,
        bool needsDatabase = true) =>
        Poll(
            async token =>
            {
                var answer = await Reader.ReadAsync(read, limit ?? ApiReader.DefaultLimit, token, needsDatabase);
                return () => show(answer);
            },
            handle,
            untilSuccess);

    /// <summary>The same for a read of several calls, which can show a part of the answer earlier.</summary>
    /// <param name="read">
    /// Uses <see cref="Reader"/> itself. Returns the action that shows the answer; it is not called for a dropped answer.
    /// </param>
    /// <param name="handle">Returns true when the page deals with a failure itself.</param>
    /// <param name="untilSuccess">Read again only after a failure and on <see cref="Poller.ReadNow"/>.</param>
    /// <param name="isFinal">The same as soon as this is true after a success, for what ends at some time.</param>
    private protected Poller Poll(
        Func<CancellationToken, Task<Action>> read,
        Func<ApiException, bool>? handle = null,
        bool untilSuccess = false,
        Func<bool>? isFinal = null)
    {
        var poller = new Poller(
            async token =>
            {
                var show = await read(token);
                return () =>
                {
                    show();
                    StateHasChanged();
                };
            },
            exception =>
            {
                if (handle?.Invoke(exception) != true)
                {
                    Notifications.Error(exception);
                }

                StateHasChanged();
            },
            untilSuccess,
            Time,
            isFinal);
        pollers.Add(poller);
        _ = RunAsync(poller);
        return poller;
    }

    /// <summary>
    /// For a read without which the page still works: says at the first failed try that it is missing (a time limit cancels it), so
    /// that the user does not have to wait for the retries.
    /// </summary>
    /// <param name="read">One call of <see cref="IApiClient"/>.</param>
    /// <param name="reportFailure">Changes what the page shows. The component is rendered afterwards.</param>
    private protected async Task<T> ReadAsync<T>(
        Func<CancellationToken, Task<T>> read, Action reportFailure, CancellationToken cancellationToken)
    {
        try
        {
            return await read(cancellationToken);
        }
        catch (Exception exception) when (exception is ApiException or OperationCanceledException)
        {
            reportFailure();
            StateHasChanged();
            throw;
        }
    }

    /// <summary>Nobody awaits the loop, so a fault of the page in it is given to Blazor here.</summary>
    private async Task RunAsync(Poller poller)
    {
        try
        {
            await poller.RunAsync();
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }
}
