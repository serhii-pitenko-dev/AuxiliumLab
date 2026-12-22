using System.Data.Common;
using System.Net.Sockets;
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
