using System.Net.Sockets;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>What counts as an error of the database, and that no part of the connection string gets out.</summary>
[TestClass]
public sealed class DatabaseErrorsTests
{
    private const string Secret = "s3cr3t";

    public required TestContext TestContext { get; init; }

    public static IEnumerable<TestDataRow<(Exception Thrown, string Reason)>> Lost =>
    [
        new((new NpgsqlException("no route"), "no route")),
        new((new InvalidOperationException("general", new NpgsqlException("no route", new SocketException())), "no route")),
        new((new IOException("general", new NpgsqlException("no route")), "no route")),
        new((new DbUpdateConcurrencyException(Secret), nameof(DbUpdateConcurrencyException))),
        new((new TimeoutException(Secret), nameof(TimeoutException))),
        new((new InvalidOperationException(Secret, new EndOfStreamException(Secret)), nameof(EndOfStreamException))),
        new((new SocketException(1, Secret), nameof(SocketException))),
    ];

    public static IEnumerable<TestDataRow<Exception>> NotLost =>
    [
        new(new InvalidOperationException("a bug")),
        new(new ArgumentException("a bug")),
        new(new OperationCanceledException()),
    ];

    [TestMethod]
    [DynamicData(nameof(Lost))]
    public async Task ErrorOfTheDatabaseIsALoss((Exception Thrown, string Reason) item)
    {
        var exception = await Assert.ThrowsExactlyAsync<DatabaseLostException>(
            () => DatabaseErrors.GuardAsync(() => Task.FromException<int>(item.Thrown)));

        Assert.AreEqual(item.Reason, exception.Reason);
        Assert.IsNull(exception.InnerException);
    }

    [TestMethod]
    [DynamicData(nameof(NotLost))]
    public async Task OtherExceptionsPassUnchanged(Exception thrown)
    {
        var exception = await Assert.ThrowsAsync<Exception>(
            () => DatabaseErrors.GuardAsync(() => Task.FromException<int>(thrown)));

        Assert.AreSame(thrown, exception);
    }

    [TestMethod]
    [DataRow("23505", "IX_series_request_key", typeof(RequestKeyTakenException))]
    [DataRow("23505", "IX_presets_normalized_name", typeof(PresetNameTakenException))]
    [DataRow("23505", "IX_trainings_request_key", typeof(RequestKeyTakenException))]
    [DataRow("23505", "IX_trainings_normalized_name", typeof(TrainingNameTakenException))]
    [DataRow("23505", "IX_experiments_request_key", typeof(RequestKeyTakenException))]
    [DataRow("23505", "IX_experiments_normalized_name", typeof(ExperimentNameRefusedException))]
    [DataRow("23505", "PK_episode_results", typeof(DatabaseLostException))]
    [DataRow("23503", "IX_series_request_key", typeof(DatabaseLostException), DisplayName = "Another error of the constraint")]
    public async Task TakenValueIsALossOnlyWhenAUserCannotRepeatIt(string sqlState, string constraint, Type expected)
    {
        var refused = new DbUpdateException(
            "general", new PostgresException("refused", "ERROR", "ERROR", sqlState, constraintName: constraint));

        var exception = await Assert.ThrowsAsync<Exception>(
            () => DatabaseErrors.GuardSaveAsync(() => Task.FromException<int>(refused)));

        Assert.IsInstanceOfType(exception, expected);
        Assert.IsNull(exception.InnerException);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(" ")]
    [DataRow("Host=127.0.0.1;Port=" + Secret + ";Password=" + Secret)]
    [DataRow("Host=127.0.0.1;" + Secret + "=1")]
    [DataRow(Secret)]
    public void UnusableConnectionStringIsALossWithoutItsContent(string? connectionString)
    {
        using var services = CreateServices(connectionString);

        var exception = Assert.ThrowsExactly<DatabaseLostException>(
            () => services.GetRequiredService<ISeriesUnitOfWorkFactory>().Create());

        Assert.DoesNotContain(Secret, exception.ToString());
        Assert.Contains("ConnectionStrings:AiSandBox", exception.Message);
    }

    [TestMethod]
    public async Task UnreachableDatabaseIsALoss()
    {
        // Port 1 on the loopback: refused at once.
        using var services = CreateServices($"Host=127.0.0.1;Port=1;Database=d;Username=u;Password={Secret}");
        await using var unit = services.GetRequiredService<ISeriesUnitOfWorkFactory>().Create();

        var exception = await Assert.ThrowsExactlyAsync<DatabaseLostException>(
            () => unit.FindAsync(1, TestContext.CancellationToken));

        Assert.Contains("127.0.0.1:1", exception.Reason);
        Assert.DoesNotContain(Secret, exception.ToString());
    }

    private static ServiceProvider CreateServices(string? connectionString)
    {
        var configuration = new TestConfiguration(
            new Dictionary<string, string?> { ["ConnectionStrings:AiSandBox"] = connectionString });
        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddSimulation(configuration)
            .BuildServiceProvider();
    }
}
