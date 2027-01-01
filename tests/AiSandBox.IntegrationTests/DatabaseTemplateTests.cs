using Npgsql;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0021, AC-45: a migrated database of a test is a copy, equal to one that the runner has migrated itself, and nobody
/// else sees what a test does with it.
/// </summary>
[TestClass]
public sealed class DatabaseTemplateTests
{
    /// <summary>The structure, one line per thing. New kinds of objects (views, triggers) are found without a change here.</summary>
    private const string Structure =
        """
        WITH spaces AS (
            SELECT oid, nspname FROM pg_namespace WHERE nspname !~ '^pg_' AND nspname <> 'information_schema')
        SELECT 'schema ' || nspname AS line FROM spaces
        UNION ALL
        SELECT concat_ws(' ', 'column', nspname, relname, relkind, attnum, attname, format_type(atttypid, atttypmod),
            attnotnull, attidentity, attgenerated, pg_get_expr(adbin, adrelid))
        FROM spaces JOIN pg_class ON relnamespace = spaces.oid
            JOIN pg_attribute ON attrelid = pg_class.oid AND attnum > 0 AND NOT attisdropped
            LEFT JOIN pg_attrdef ON adrelid = attrelid AND adnum = attnum
        WHERE relkind IN ('r', 'p', 'v', 'm')
        UNION ALL
        SELECT concat_ws(' ', 'constraint', nspname, conrelid::regclass, conname, pg_get_constraintdef(pg_constraint.oid))
        FROM spaces JOIN pg_constraint ON connamespace = spaces.oid
        UNION ALL
        SELECT concat_ws(' ', 'index', indexdef) FROM spaces JOIN pg_indexes ON schemaname = nspname
        UNION ALL
        SELECT concat_ws(' ', 'view', nspname, relname, pg_get_viewdef(pg_class.oid))
        FROM spaces JOIN pg_class ON relnamespace = spaces.oid WHERE relkind IN ('v', 'm')
        UNION ALL
        SELECT concat_ws(' ', 'trigger', pg_get_triggerdef(pg_trigger.oid))
        FROM spaces JOIN pg_class ON relnamespace = spaces.oid JOIN pg_trigger ON tgrelid = pg_class.oid WHERE NOT tgisinternal
        UNION ALL
        SELECT concat_ws(' ', 'function', nspname, proname, prosrc) FROM spaces JOIN pg_proc ON pronamespace = spaces.oid
        ORDER BY 1
        """;

    private const string Tables =
        """
        SELECT format('%I.%I', nspname, relname) FROM pg_class JOIN pg_namespace ON pg_namespace.oid = relnamespace
        WHERE relkind IN ('r', 'p', 'v', 'm') AND nspname !~ '^pg_' AND nspname <> 'information_schema' ORDER BY 1
        """;

    /// <summary>The next ids.</summary>
    private const string Sequences =
        "SELECT concat_ws(' ', schemaname, sequencename, start_value, increment_by, coalesce(last_value, -1)) FROM pg_sequences ORDER BY 1";

    /// <summary>With xmin (the transaction that wrote the row): two runs of the runner cannot give the same.</summary>
    private const string HistoryWithTransactions =
        """
        SELECT concat_ws(' ', "MigrationId", xmin) FROM simulation."__EFMigrationsHistory"
        UNION ALL SELECT concat_ws(' ', "MigrationId", xmin) FROM statistics."__EFMigrationsHistory" ORDER BY 1
        """;

    /// <summary>Fixed times and no ids: two equal databases are equal after it too, also in their next ids and their views.</summary>
    private const string AddRows =
        """
        INSERT INTO simulation.series (
            seed, used_threads, state, queue_position, won, lost, failed, running_time, latest_run_episodes, latest_run_time,
            created, first_started, ended, actor_brain, actor_speed, vision_radius, episodes, max_turns,
            map_block_share_percent, map_height, map_width, map_enemy_count, map_enemy_distance, enemy_speed,
            enemy_vision_radius, enemy_brain, enemy_way, enemy_value)
        VALUES (7, 1, 5, 1, 1, 1, 0, '1 s', 2, '1 s', '2026-01-01Z', '2026-01-01Z', '2026-01-02Z', 1, 3, 5, 2, 200, 20, 10, 10,
            0, 5, 2, 5, 4, 1, 0);
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path)
        SELECT id, number, number, 9, 20, 20, 1, 12 FROM simulation.series, generate_series(1, 2) number;
        INSERT INTO simulation.presets (name, normalized_name, map_width, map_height, map_block_share_percent, max_turns,
            actor_speed, actor_brain, vision_radius, map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius,
            enemy_brain, enemy_way, enemy_value)
        VALUES ('Second', 'SECOND', 10, 10, 20, 200, 3, 1, 5, 0, 5, 2, 5, 4, 1, 0);
        """;

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task CopyIsEqualToADatabaseThatTheRunnerHasMigrated()
    {
        var migrated = await server.CreateDatabaseAsync(Token);
        var run = await MigrationRunner.RunAsync(migrated, Token);
        Assert.AreEqual(0, run.ExitCode, run.Output);
        var copy = await server.CreateMigratedDatabaseAsync(Token);

        var expected = await DescribeAsync(migrated);

        // Not two empty ones.
        Assert.Contains("schema statistics", expected);
        Assert.Contains(line => line.StartsWith("constraint simulation simulation.episode_results", StringComparison.Ordinal), expected);
        Assert.Contains(line => line.StartsWith("index CREATE UNIQUE INDEX", StringComparison.Ordinal), expected);
        Assert.Contains(line => line.StartsWith("simulation.presets:", StringComparison.Ordinal) && line.Contains("\"Default\"", StringComparison.Ordinal), expected);
        Assert.HasCount(17, expected.Where(line => line.Contains("__EFMigrationsHistory\": ", StringComparison.Ordinal)));
        Assert.AreSequenceEqual(expected, await DescribeAsync(copy));

        // The next ids, and what the views make of rows.
        await PostgresServer.ExecuteAsync(migrated, AddRows, Token);
        await PostgresServer.ExecuteAsync(copy, AddRows, Token);
        var filled = await DescribeAsync(migrated);
        Assert.AreNotEqual(expected.Length, filled.Length);
        Assert.AreSequenceEqual(filled, await DescribeAsync(copy));
    }

    [TestMethod]
    public async Task RowsAndTablesOfOneCopyAreNotInAnother()
    {
        var changed = await server.CreateMigratedDatabaseAsync(Token);
        var other = await server.CreateMigratedDatabaseAsync(Token);
        var before = await DescribeAsync(changed);
        Assert.AreSequenceEqual(before, await DescribeAsync(other));

        await PostgresServer.ExecuteAsync(
            changed,
            AddRows + """
            ALTER TABLE simulation.series ADD COLUMN of_the_test integer;
            ALTER TABLE simulation.episode_results DROP COLUMN shortest_path;
            DELETE FROM simulation.presets WHERE name = 'Default';
            CREATE TABLE statistics.of_the_test (id integer);
            """,
            Token);

        Assert.IsNotEmpty((await DescribeAsync(changed)).Except(before));
        Assert.AreSequenceEqual(before, await DescribeAsync(other));
        Assert.AreSequenceEqual(before, await DescribeAsync(await server.CreateMigratedDatabaseAsync(Token)));
    }

    [TestMethod]
    public async Task RunnerRunsOnceForAllThatAsk()
    {
        // A server of its own: nobody has asked it yet.
        await using var fresh = await PostgresServer.StartAsync(Token);

        // The first one gives up; the others do not fail with it.
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => fresh.CreateMigratedDatabaseAsync(new CancellationToken(canceled: true)));
        var databases = (await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(() => fresh.CreateMigratedDatabaseAsync(Token), Token)))).ToList();
        databases.Add(await fresh.CreateMigratedDatabaseAsync(Token));
        databases.Add(await fresh.CreateMigratedDatabaseAsync(Token));

        Assert.HasCount(10, databases.Distinct());
        var histories = new List<string>();
        foreach (var database in databases)
        {
            var history = await PostgresServer.QueryAsync(database, HistoryWithTransactions, Token);
            Assert.HasCount(17, history);
            histories.Add(string.Join('\n', history));
        }

        // Every row was written by the same transaction, so all come from one run.
        Assert.HasCount(1, histories.Distinct());

        // One migrated source next to the ten copies, and nobody can change it.
        Assert.AreSequenceEqual(
            ["false"],
            await PostgresServer.QueryAsync(
                databases[0],
                @"SELECT datallowconn::text FROM pg_database WHERE NOT datistemplate AND datname NOT LIKE 'test\_%' AND datname <> 'postgres'",
                Token));
    }

    [TestMethod]
    public async Task ReadOnlyAndStoppedServerOfAClassDoesNotDisturbTheOthers()
    {
        await using var own = await PostgresServer.StartAsync(Token, canBeStopped: true);
        var ownDatabase = await own.CreateDatabaseAsync(Token);
        await PostgresServer.ExecuteAsync(ownDatabase, "CREATE TABLE of_the_test (id integer)", Token);

        // Work of another class that has begun before and ends after it.
        await using var connection = new NpgsqlConnection(await server.CreateMigratedDatabaseAsync(Token));
        await connection.OpenAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        await ExecuteAsync("CREATE TABLE of_the_test (id integer)");

        await own.SetReadOnlyAsync(ownDatabase, readOnly: true, Token);
        var refused = await Assert.ThrowsExactlyAsync<PostgresException>(
            () => PostgresServer.ExecuteAsync(ownDatabase, "INSERT INTO of_the_test VALUES (1)", Token));
        Assert.AreEqual(PostgresErrorCodes.ReadOnlySqlTransaction, refused.SqlState);
        await AssertOthersWorkAsync();

        await own.StopAsync(Token);
        await Assert.ThrowsAsync<NpgsqlException>(() => PostgresServer.QueryAsync(ownDatabase, "SELECT 'x'", Token));
        await AssertOthersWorkAsync();

        await transaction.CommitAsync(Token);

        async Task AssertOthersWorkAsync()
        {
            await ExecuteAsync("INSERT INTO of_the_test VALUES (1)");
            await PostgresServer.ExecuteAsync(await server.CreateMigratedDatabaseAsync(Token), AddRows, Token);
        }

        async Task ExecuteAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync(Token);
        }
    }

    /// <summary>Structure, next ids and the rows of every table and view, one line each.</summary>
    private async Task<string[]> DescribeAsync(string database)
    {
        var lines = new List<string>(await PostgresServer.QueryAsync(database, Structure, Token));
        lines.AddRange(await PostgresServer.QueryAsync(database, Sequences, Token));
        foreach (var table in await PostgresServer.QueryAsync(database, Tables, Token))
        {
            lines.AddRange((await PostgresServer.QueryAsync(
                database, $"SELECT to_jsonb(item)::text FROM {table} item ORDER BY 1", Token)).Select(row => $"{table}: {row}"));
        }

        return [.. lines];
    }
}
