using System.Net;
using System.Net.Sockets;
using Npgsql;
using Testcontainers.PostgreSql;

namespace AiSandBox.IntegrationTests;

/// <summary>The tests' own PostgreSQL container on a free port, never the Compose database.</summary>
internal sealed class PostgresServer : IAsyncDisposable
{
    // Without the token of a test: a cancelled one does not stop the server of the others.
    private static readonly Lazy<Task<PostgresServer>> Shared = new(() => StartAsync(CancellationToken.None));

    private readonly PostgreSqlContainer container;
    private readonly CancellationTokenSource stop = new();
    private readonly Lazy<Task<string>> template;

    private PostgresServer(string password, int? hostPort)
    {
        Password = password;

        // The databases of all tests of the process live in the shared one.
        var builder = new PostgreSqlBuilder("postgres:18").WithPassword(password).WithCommand("-c", "max_connections=500");
        container = (hostPort is { } port ? builder.WithPortBinding(port, PostgreSqlBuilder.PostgreSqlPort) : builder).Build();
        template = new(() => CreateTemplateAsync(stop.Token));
    }

    /// <summary>Unique, so a test can look for it in output and logs.</summary>
    public string Password { get; }

    /// <param name="canBeStopped">
    /// The server keeps its address over <see cref="StopAsync"/> and <see cref="StartAgainAsync"/>; otherwise Docker gives
    /// it a new port at every start.
    /// </param>
    public static async Task<PostgresServer> StartAsync(CancellationToken cancellationToken, bool canBeStopped = false)
    {
        var server = new PostgresServer($"pw-{Guid.NewGuid():N}", canBeStopped ? GetFreePort() : null);
        try
        {
            await server.container.StartAsync(cancellationToken);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// The one server of all test classes that do not stop, pause or block theirs; the first caller starts it. No test class
    /// disposes it, see <see cref="DisposeSharedAsync"/>.
    /// </summary>
    public static Task<PostgresServer> GetSharedAsync(CancellationToken cancellationToken) =>
        Shared.Value.WaitAsync(cancellationToken);

    /// <summary>For the end of the test process.</summary>
    public static async Task DisposeSharedAsync()
    {
        if (!Shared.IsValueCreated)
        {
            return;
        }

        // One that did not start has already removed itself, and its error is that of the tests.
        await ((Task)Shared.Value).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (Shared.Value.IsCompletedSuccessfully)
        {
            await (await Shared.Value).DisposeAsync();
        }
    }

    /// <summary>Creates an empty database and returns its connection string.</summary>
    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) =>
        CreateDatabaseAsync($"test_{Guid.NewGuid():N}", source: null, cancellationToken);

    /// <summary>
    /// Creates a database with the tables of all contexts and returns its connection string. It is a copy of a database that the
    /// real runner has migrated once for this server. If that failed, every caller fails with the output of the runner.
    /// </summary>
    public async Task<string> CreateMigratedDatabaseAsync(CancellationToken cancellationToken) =>
        await CreateDatabaseAsync(
            $"test_{Guid.NewGuid():N}", await template.Value.WaitAsync(cancellationToken), cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => container.StopAsync(cancellationToken);

    public Task StartAgainAsync(CancellationToken cancellationToken) => container.StartAsync(cancellationToken);

    public Task PauseAsync(CancellationToken cancellationToken) => container.PauseAsync(cancellationToken);

    public Task UnpauseAsync(CancellationToken cancellationToken) => container.UnpauseAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        if (template.IsValueCreated)
        {
            await ((Task)template.Value).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        await container.DisposeAsync();
        stop.Dispose();
    }

    /// <summary>
    /// A database that can be read but not written, or writable again. The setting counts only for new connections, so the
    /// open ones are closed, also in the pool: otherwise the next request of a test could get a dead one and a 503.
    /// </summary>
    public async Task SetReadOnlyAsync(string connectionString, bool readOnly, CancellationToken cancellationToken)
    {
        // Not from inside the database: a read-only one could not be repaired.
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        await ExecuteAsync(
            container.GetConnectionString(),
            $"ALTER DATABASE {name} SET default_transaction_read_only = {(readOnly ? "on" : "off")}",
            cancellationToken);
        await ExecuteAsync(
            container.GetConnectionString(),
            $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{name}'",
            cancellationToken);
        NpgsqlConnection.ClearAllPools();
    }

    public static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Returns the first column of all rows.</summary>
    public static async Task<string[]> QueryAsync(
        string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return [.. values];
    }

    /// <param name="source">The database that is copied. Null: the new one is empty.</param>
    private async Task<string> CreateDatabaseAsync(string name, string? source, CancellationToken cancellationToken)
    {
        await ExecuteAsync(
            container.GetConnectionString(),
            source is null ? $"CREATE DATABASE {name}" : $"CREATE DATABASE {name} TEMPLATE {source}",
            cancellationToken);
        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    /// <summary>Returns the name of a migrated database to which nothing is connected and nothing can connect.</summary>
    private async Task<string> CreateTemplateAsync(CancellationToken cancellationToken)
    {
        var name = $"template_{Guid.NewGuid():N}";
        var run = await MigrationRunner.RunAsync(
            await CreateDatabaseAsync(name, source: null, cancellationToken), cancellationToken);
        Assert.AreEqual(0, run.ExitCode, run.Output.Replace(Password, "***", StringComparison.Ordinal));

        // PostgreSQL refuses to copy a database that somebody is connected to.
        await ExecuteAsync(
            container.GetConnectionString(), $"ALTER DATABASE {name} WITH ALLOW_CONNECTIONS false", cancellationToken);
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                var connected = await QueryAsync(
                    container.GetConnectionString(),
                    $"SELECT concat_ws(' ', pid, backend_type, state) FROM pg_stat_activity WHERE datname = '{name}'",
                    cancellationToken);
                return (connected.Length == 0, $"Still connected to the template: {string.Join("; ", connected)}");
            },
            cancellationToken);
        return name;
    }

    // Docker binds the port also in its Linux machine, whose outgoing connections use 32768 to 60999; Windows does not see
    // those. Random, because runs in several clones can choose at the same time.
    private static int GetFreePort()
    {
        const int attempts = 100;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            var port = Random.Shared.Next(20000, 32000);
            try
            {
                // Exclusive and for both protocols: otherwise a program that listens only on localhost is not seen.
                using var listener = TcpListener.Create(port);
                listener.ExclusiveAddressUse = true;
                listener.Start();
                return port;
            }
            catch (SocketException exception) when (
                exception.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
            {
                // Taken, or excluded by Windows.
            }
        }

        throw new InvalidOperationException($"No free port between 20000 and 31999 in {attempts} attempts.");
    }

    /// <summary>Returns which of the contexts' schemas exist, in alphabetical order.</summary>
    public static Task<string[]> GetContextSchemasAsync(string connectionString, CancellationToken cancellationToken) =>
        QueryAsync(
            connectionString,
            "SELECT nspname::text FROM pg_namespace WHERE nspname IN ('simulation', 'statistics') ORDER BY 1",
            cancellationToken);
}
