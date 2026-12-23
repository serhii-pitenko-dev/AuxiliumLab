using Npgsql;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// A transaction of the test, open until it is ended. What it locks or has inserted lets the statements of Host wait, so a
/// test decides the order of two transactions.
/// </summary>
internal sealed class TestTransaction : IAsyncDisposable
{
    private readonly NpgsqlConnection connection;

    private TestTransaction(NpgsqlConnection connection) => this.connection = connection;

    /// <param name="sql">Run in the new transaction.</param>
    public static async Task<TestTransaction> BeginAsync(string database, string sql, CancellationToken cancellationToken)
    {
        // Without a pool: a transaction that a failed test has left open ends with its connection.
        var transaction = new TestTransaction(new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(database) { Pooling = false }.ConnectionString));
        await transaction.connection.OpenAsync(cancellationToken);
        await transaction.ExecuteAsync($"BEGIN; {sql}", cancellationToken);
        return transaction;
    }

    public Task CommitAsync(CancellationToken cancellationToken) => ExecuteAsync("COMMIT", cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken) => ExecuteAsync("ROLLBACK", cancellationToken);

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
