namespace AiSandBox.UI.Web.Api;

internal static class TimeLimit
{
    /// <summary>Ends the call when it takes too long.</summary>
    /// <exception cref="ApiException"><see cref="ApiException.NoAnswer"/>: there was no answer within the limit.</exception>
    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> call, TimeSpan limit, TimeProvider time, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(limit, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            return await call(either.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(ApiException.NoAnswer, innerException: exception);
        }
    }
}
