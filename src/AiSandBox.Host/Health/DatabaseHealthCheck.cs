using Npgsql;

namespace AiSandBox.Host.Health;

/// <summary>Checks that the database answers a trivial query within <see cref="Limit"/>.</summary>
public sealed partial class DatabaseHealthCheck(IConfiguration configuration, ILogger<DatabaseHealthCheck> logger)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken)
    {
        if (CreateConnection() is not { } connection)
        {
            LogInvalidConnectionString();
            return false;
        }

        var queryCancellation = new CancellationTokenSource();
        var query = Task.Run(() => QueryAsync(connection, queryCancellation.Token), CancellationToken.None);
        try
        {
            // The limit is on the waiting, not on the query: the driver can react to cancellation much later.
            await query.WaitAsync(Limit, cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            LogNoResultInTime(Limit.TotalSeconds);
            return false;
        }
        catch (NpgsqlException exception)
        {
            LogFailed(exception.Message);
            return false;
        }
        finally
        {
            _ = EndQueryAsync(query, queryCancellation);
        }
    }

    /// <summary>Returns null when the connection string is missing or malformed. Does not connect.</summary>
    private NpgsqlConnection? CreateConnection()
    {
        try
        {
            // The timeouts make an abandoned query end soon after the limit; without a pool it leaves no connection.
            var settings = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("AiSandBox"))
            {
                Pooling = false,
                Timeout = (int)Limit.TotalSeconds,
                CommandTimeout = (int)Limit.TotalSeconds,
                CancellationTimeout = 1000,
            };
            return new NpgsqlConnection(settings.ConnectionString);
        }
        catch (ArgumentException)
        {
            // Not logged: the driver's exception can contain a part of the value.
            return null;
        }
    }

    private static async Task QueryAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using (connection)
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }

    /// <summary>Cancels a query nobody waits for any more and observes its exception.</summary>
    private static async Task EndQueryAsync(Task query, CancellationTokenSource queryCancellation)
    {
        using (queryCancellation)
        {
            await queryCancellation.CancelAsync().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await query.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Database check failed: ConnectionStrings:AiSandBox is missing or malformed")]
    private partial void LogInvalidConnectionString();

    [LoggerMessage(LogLevel.Warning, "Database check failed: no result within {LimitSeconds} seconds")]
    private partial void LogNoResultInTime(double limitSeconds);

    [LoggerMessage(LogLevel.Warning, "Database check failed: {Reason}")]
    private partial void LogFailed(string reason);
}
