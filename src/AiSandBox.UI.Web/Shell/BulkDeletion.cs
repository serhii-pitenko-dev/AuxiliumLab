using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using MudBlazor;

namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// Deletes the ticked rows of a page: asks once, then sends one deletion after another. Every row is sent at most once, whatever
/// the answer is. A page has one, so there is never a second deletion at the same time.
/// </summary>
public sealed class BulkDeletion
{
    private readonly IDialogService dialogs;
    private readonly CommandSender commands;
    private readonly Notifications notifications;
    private readonly Action changed;

    /// <summary>Those that were confirmed, until the last one has its answer.</summary>
    private IReadOnlyList<ListedRowDto> confirmed = [];

    /// <param name="dialogs">Of MudBlazor.</param>
    /// <param name="commands">Sends the deletions.</param>
    /// <param name="notifications">Shows the result.</param>
    /// <param name="changed">The page draws the progress and the ticks anew.</param>
    internal BulkDeletion(
        IDialogService dialogs, CommandSender commands, Notifications notifications, Action changed)
    {
        this.dialogs = dialogs;
        this.commands = commands;
        this.notifications = notifications;
        this.changed = changed;
    }

    /// <summary>From the press of the button, so also while the dialog is open.</summary>
    public bool IsBusy { get; private set; }

    /// <summary><c>Deleting 2 of 5</c>, null while nothing is sent.</summary>
    public string? Progress { get; private set; }

    /// <summary>The row is one of those that are being deleted.</summary>
    public bool Has(long id) => confirmed.Any(row => row.Id == id);

    /// <param name="kind">What the rows are.</param>
    /// <param name="selection">Loses the ticks of the rows that are gone. The others keep theirs.</param>
    /// <param name="send">Sends the deletion of the row with this id.</param>
    /// <param name="left">Cancelled when the list is left: nothing more is sent then, but what was sent is finished.</param>
    /// <returns>Whether something was sent, so that the list has to be read again.</returns>
    public async Task<bool> RunAsync(
        DeletedKind kind, RowSelection selection, Func<long, CancellationToken, Task> send, CancellationToken left)
    {
        // Before the first await: the second click of a double click comes before the button is drawn as disabled.
        if (IsBusy || selection.Count == 0)
        {
            return false;
        }

        IsBusy = true;
        try
        {
            // Highest id first: a waiting training that plays against the model of an older one has to go before it. What is
            // ticked, or ends, while the dialog is open changes nothing here.
            var rows = selection.Rows;
            if (!await DeletionDialog.AskAsync(dialogs, kind, rows) || left.IsCancellationRequested)
            {
                return false;
            }

            confirmed = rows;
            var result = await SendAsync(rows, selection, send, left);
            Report(kind, result);
            return true;
        }
        finally
        {
            confirmed = [];
            Progress = null;
            IsBusy = false;
            changed();
        }
    }

    private async Task<DeletionResult> SendAsync(
        IReadOnlyList<ListedRowDto> rows,
        RowSelection selection,
        Func<long, CancellationToken, Task> send,
        CancellationToken left)
    {
        var deleted = 0;
        List<(ListedRowDto, ApiException)> refused = [];
        for (var index = 0; index < rows.Count && !left.IsCancellationRequested; index++)
        {
            var row = rows[index];
            Progress = $"Deleting {Format.Count(index + 1)} of {Format.Count(rows.Count)}";
            changed();
            try
            {
                await commands.SendAsync(token => send(row.Id, token));
            }
            catch (ApiException exception) when (IsGone(exception))
            {
                // Somebody else was faster.
            }
            catch (ApiException exception) when (exception.IsUnavailable)
            {
                return new DeletionResult(rows.Count, deleted, refused, (row, exception));
            }
            catch (ApiException exception)
            {
                refused.Add((row, exception));
                continue;
            }

            deleted++;
            selection.Untick([row.Id]);
        }

        return new DeletionResult(rows.Count, deleted, refused, Lost: null);
    }

    private static bool IsGone(ApiException exception) =>
        exception.Code is ErrorCodes.TrainingNotFound or ErrorCodes.SeriesNotFound or ErrorCodes.RecordingNotFound;

    private void Report(DeletedKind kind, DeletionResult result)
    {
        var text = DeletionTexts.GetResult(kind, result);
        if (result.Failure is { } failure)
        {
            notifications.Error(failure, text: text);
        }
        else if (result.NotTried > 0)
        {
            notifications.Warning(text);
        }
        else
        {
            notifications.Success(text);
        }
    }
}
