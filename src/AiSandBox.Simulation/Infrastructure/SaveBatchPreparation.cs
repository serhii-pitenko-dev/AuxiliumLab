using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AiSandBox.Simulation.Infrastructure;

/// <summary>
/// Prepares the statements of a big save. EF Core sends one INSERT per result, all with the same text; prepared, the
/// database parses and plans it once per connection and not 1,000 times per batch. The driver keeps prepared statements
/// with the pooled connection, so later saves find them there.
/// </summary>
/// <remarks>
/// Not the setting <c>Max Auto Prepare</c> of the driver: in Npgsql 11.0.0 a failed or cancelled save can leave a pooled
/// connection with a broken statement (npgsql issues 6391, 6755, 6803). Preparing on request does not have these errors.
/// </remarks>
internal sealed class SaveBatchPreparation : DbCommandInterceptor
{
    /// <summary>Fewer parameters are only a few statements: preparing them gains nothing.</summary>
    private const int MinParameters = 100;

    public static readonly SaveBatchPreparation Instance = new();

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.CommandSource == CommandSource.SaveChanges && command.Parameters.Count >= MinParameters)
        {
            await command.PrepareAsync(cancellationToken);
        }

        return result;
    }
}
