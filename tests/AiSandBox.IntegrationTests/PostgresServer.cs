using System.Net;
using System.Net.Sockets;
using Npgsql;
using Testcontainers.PostgreSql;

namespace AiSandBox.IntegrationTests;

/// <summary>The tests' own PostgreSQL container on a free port, never the Compose database.</summary>
internal sealed class PostgresServer : IAsyncDisposable
{
    private readonly PostgreSqlContainer container;

    private PostgresServer(string password, int? hostPort)
    {
        Password = password;
        var builder = new PostgreSqlBuilder("postgres:18").WithPassword(password);
        container = (hostPort is { } port ? builder.WithPortBinding(port, PostgreSqlBuilder.PostgreSqlPort) : builder).Build();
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

    /// <summary>Creates an empty database and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteAsync(container.GetConnectionString(), $"CREATE DATABASE {name}", cancellationToken);
        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    /// <summary>Creates a database with the tables of all contexts and returns its connection string.</summary>
    public async Task<string> CreateMigratedDatabaseAsync(CancellationToken cancellationToken)
    {
        var database = await CreateDatabaseAsync(cancellationToken);
        var run = await MigrationRunner.RunAsync(database, cancellationToken);
        Assert.AreEqual(0, run.ExitCode, run.Output);
        return database;
    }

    public Task StopAsync(CancellationToken cancellationToken) => container.StopAsync(cancellationToken);

    public Task StartAgainAsync(CancellationToken cancellationToken) => container.StartAsync(cancellationToken);

    public Task PauseAsync(CancellationToken cancellationToken) => container.PauseAsync(cancellationToken);

    public Task UnpauseAsync(CancellationToken cancellationToken) => container.UnpauseAsync(cancellationToken);

    public ValueTask DisposeAsync() => container.DisposeAsync();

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

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Returns which of the contexts' schemas exist, in alphabetical order.</summary>
    public static Task<string[]> GetContextSchemasAsync(string connectionString, CancellationToken cancellationToken) =>
        QueryAsync(
            connectionString,
            "SELECT nspname::text FROM pg_namespace WHERE nspname IN ('simulation', 'statistics') ORDER BY 1",
            cancellationToken);
}
