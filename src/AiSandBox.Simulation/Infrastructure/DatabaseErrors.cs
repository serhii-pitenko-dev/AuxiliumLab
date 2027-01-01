using System.Data.Common;
using System.Net.Sockets;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>
/// The one place that tells an error of the database from a fault of the program. All access to the database goes through
/// it.
/// </summary>
internal static class DatabaseErrors
{
    /// <exception cref="DatabaseLostException">
    /// The database failed. Other exceptions, also a cancellation, pass unchanged.
    /// </exception>
    public static async Task<T> GuardAsync<T>(Func<Task<T>> access)
    {
        try
        {
            return await access();
        }
        catch (Exception exception) when (FindReason(exception) is not null)
        {
            throw new DatabaseLostException(FindReason(exception)!);
        }
    }

    /// <summary>
    /// <see cref="GuardAsync"/> for a save. The database refuses it also when a unique value was taken by somebody else in
    /// the meantime. For the values that a user can repeat this is an answer and not a loss.
    /// </summary>
    /// <exception cref="RequestKeyTakenException">Nothing was saved.</exception>
    /// <exception cref="ExperimentNameRefusedException">Nothing was saved.</exception>
    /// <exception cref="PresetNameTakenException">Nothing was saved.</exception>
    /// <exception cref="TrainingNameTakenException">Nothing was saved.</exception>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    public static Task<T> GuardSaveAsync<T>(Func<Task<T>> save) => GuardAsync(async () =>
    {
        try
        {
            return await save();
        }
        catch (DbUpdateException refused) when (FindTakenValue(refused) is not null)
        {
            // Without the inner exception, which would make it a loss again.
            throw FindTakenValue(refused)!;
        }
    });

    /// <summary>Checks the text only; does not connect.</summary>
    /// <exception cref="DatabaseLostException">The connection string is missing or malformed.</exception>
    public static void CheckConnectionString(string? connectionString)
    {
        // NpgsqlConnection accepts an empty string and fails only when it opens.
        var usable = !string.IsNullOrWhiteSpace(connectionString);
        if (usable)
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
            }
            catch (ArgumentException)
            {
                usable = false;
            }
        }

        if (!usable)
        {
            // Fixed text: the driver's exception can contain a part of the value.
            throw new DatabaseLostException($"ConnectionStrings:{SimulationDbContext.ConnectionStringName} is missing or malformed.");
        }
    }

    /// <summary>Null for every other error, also for a repeated key of any other table.</summary>
    private static Exception? FindTakenValue(DbUpdateException refused) =>
        refused.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
            ? violation.ConstraintName switch
            {
                SeriesMapping.RequestKeyIndex or TrainingMapping.RequestKeyIndex or ExperimentMapping.RequestKeyIndex =>
                    new RequestKeyTakenException(),
                ExperimentMapping.NameIndex => new ExperimentNameRefusedException(),
                TrainingMapping.NameIndex => new TrainingNameTakenException(),
                SavedPresetMapping.NameIndex => new PresetNameTakenException(),
                _ => null,
            }
            : null;

    /// <summary>
    /// Returns null when it is not an error of the database. EF Core wraps connection errors in an
    /// <see cref="InvalidOperationException"/>, so the inner exceptions are looked at too.
    /// </summary>
    private static string? FindReason(Exception exception)
    {
        string? type = null;
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException)
            {
                return current.Message;
            }

            if (current is DbUpdateConcurrencyException or TimeoutException or IOException or SocketException)
            {
                type ??= current.GetType().Name;
            }
        }

        return type;
    }
}
