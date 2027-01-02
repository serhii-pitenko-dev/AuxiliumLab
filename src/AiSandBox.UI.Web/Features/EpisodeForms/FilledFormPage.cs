using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.AspNetCore.Components;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// The base of a page with a form for something new, which can be filled from something that exists, see <see cref="FormSource"/>.
/// The form is not there before its source has been read, so an answer never replaces a value of the user.
/// </summary>
public abstract class FilledFormPage : PollingComponent
{
    private Poller? sourcePoller;

    /// <summary>The id of the series or training to repeat. A text, because a number that cannot be read would break the page.</summary>
    [SupplyParameterFromQuery(Name = Routes.LikeParameter)]
    public string? Like { get; set; }

    /// <summary>Null: the form has its defaults.</summary>
    private protected FormSource? Source { get; private set; }

    /// <summary>A filled form can have a model that is deleted, so it is not sent before the models are known.</summary>
    private protected bool CanSend(ModelList models) =>
        Source is null or { Problem: not null } || (!Source.IsPending && models.IsAvailable);

    protected override void OnInitialized()
    {
        Source = FindSource();
        if (Source is not null)
        {
            sourcePoller = Poll(ReadSourceAsync, untilSuccess: true);
        }
    }

    /// <summary>
    /// The page stays the same component when only its address changes. Without a source in the new one the form stays as it is.
    /// </summary>
    protected override void OnParametersSet()
    {
        if (FindSource() is not { } next || next.Address == Source?.Address)
        {
            return;
        }

        Source = next;
        DropForm();
        if (sourcePoller is null)
        {
            sourcePoller = Poll(ReadSourceAsync, untilSuccess: true);
        }
        else
        {
            sourcePoller.ReadNow();
        }
    }

    /// <summary>What the address says now.</summary>
    private protected abstract FormSource? FindSource();

    /// <summary>Reads the source with <see cref="ReadSourceAsync{T}"/>.</summary>
    /// <returns>Keeps the answer, and calls <see cref="FormSource.Accept"/> or <see cref="FormSource.Refuse"/>.</returns>
    private protected abstract Task<Action> ReadSourceAsync(FormSource source, long id, CancellationToken cancellationToken);

    /// <summary>
    /// Makes the form, with what has been read until now; the answers come in any order. Called when the source is not pending any
    /// more.
    /// </summary>
    private protected abstract void Start();

    /// <summary>The address has another source.</summary>
    private protected abstract void DropForm();

    private protected Task<T> ReadSourceAsync<T>(
        FormSource source, Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken) =>
        Reader.ReadAsync(token => ReadAsync(read, source.ReportFailure, token), cancellationToken);

    protected void ReadSourceAgain() => sourcePoller?.ReadNow();

    private async Task<Action> ReadSourceAsync(CancellationToken cancellationToken)
    {
        var source = Source!;
        Action take = source.RefuseAsMissing;
        if (source.Id is { } id)
        {
            try
            {
                take = await ReadSourceAsync(source, id, cancellationToken);
            }
            catch (ApiException exception) when (
                exception.Code is ErrorCodes.SeriesNotFound or ErrorCodes.TrainingNotFound or ErrorCodes.ExperimentNotFound)
            {
                // Only this gives the defaults.
            }
        }

        return () =>
        {
            take();
            Start();
        };
    }
}
