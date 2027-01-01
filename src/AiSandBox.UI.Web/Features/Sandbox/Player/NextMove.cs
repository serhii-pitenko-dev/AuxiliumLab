using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

internal enum NextMoveState
{
    /// <summary>There is no map yet, so the actors are not known.</summary>
    Unknown,

    /// <summary>All actors are chosen.</summary>
    NoActor,

    NoModel,
    Reading,

    /// <summary>See <see cref="NextMove.Failure"/>.</summary>
    Failed,

    /// <summary>The episode has ended, and no step after the shown one is one of this actor.</summary>
    NoMoreMoves,

    /// <summary>The same while Host still plays.</summary>
    NotPlayedYet,

    /// <summary>There is a next step, but without probabilities.</summary>
    NoData,

    Known,
}

/// <summary>
/// The first step of the chosen actor after the shown one. Hundreds of steps of others can lie before it, so it is looked for in
/// the steps that the player has, and then asked for with one read. What was found stays right until this step is shown, so
/// playing needs at most one read for each move of the actor.
/// </summary>
/// <param name="player">Says what is shown and chosen.</param>
/// <param name="source">The episode.</param>
/// <param name="reportChange">Is called when a read has changed something, never by <see cref="Update"/> itself.</param>
internal sealed class NextMove(EpisodePlayer player, IEpisodeSource source, Action reportChange) : IDisposable
{
    /// <summary>The id of the actor that the fields below belong to. Null when nothing is looked for.</summary>
    private int? actor;

    /// <summary>No step after <see cref="from"/> up to <see cref="clear"/> is one of the actor.</summary>
    private int from;

    private int clear;

    /// <summary>The first step of the actor after <see cref="from"/>. Null while it is not found.</summary>
    private ViewedStepDto? next;

    /// <summary>Null while nothing is read. Cancelled when the answer is not needed any more.</summary>
    private CancellationTokenSource? reading;

    /// <summary>What was shown and known when the read was refused.</summary>
    private (int Shown, EpisodeProgress Progress) failedAt;

    private bool isClosed;

    public NextMoveState State { get; private set; }

    /// <summary>Only of <see cref="NextMoveState.NoData"/> and <see cref="NextMoveState.Known"/>.</summary>
    public ViewedStepDto? Step => State is NextMoveState.NoData or NextMoveState.Known ? next : null;

    /// <summary>Why the read was refused. Null when it was not.</summary>
    public ApiException? Failure { get; private set; }

    public void Dispose()
    {
        isClosed = true;
        StopReading();
    }

    /// <summary>After every change of the player: another step, actor or progress.</summary>
    public void Update()
    {
        if (isClosed)
        {
            return;
        }

        var chosen = player.ChosenActor is { HasModel: true } withModel ? withModel.Id : (int?)null;
        if (chosen != actor)
        {
            actor = chosen;
            BeginAt(player.Shown);
        }

        if (chosen is not { } id)
        {
            State = player.Map is null ? NextMoveState.Unknown
                : player.Choice == ActorChoice.All ? NextMoveState.NoActor
                : NextMoveState.NoModel;
            return;
        }

        Search(id, player.Shown);
        State = GetState();
        if (State != NextMoveState.Reading)
        {
            StopReading();
        }
        else if (reading is null)
        {
            reading = new CancellationTokenSource();
            _ = player.RunAsync(token => ReadAsync(id, clear + 1, token), reading.Token);
        }
    }

    private NextMoveState GetState()
    {
        if (next is not null)
        {
            return next.Probabilities is null ? NextMoveState.NoData : NextMoveState.Known;
        }

        if (clear >= player.Progress.Steps)
        {
            return player.Progress.End is null ? NextMoveState.NotPlayedYet : NextMoveState.NoMoreMoves;
        }

        // Not asked for again at every step while it plays.
        if (Failure is not null && (player.IsPlaying || failedAt == (player.Shown, player.Progress)))
        {
            return NextMoveState.Failed;
        }

        Failure = null;
        return NextMoveState.Reading;
    }

    private void BeginAt(int shown)
    {
        StopReading();
        (from, clear, next, Failure) = (shown, shown, null, null);
    }

    /// <summary>Uses what is known and the steps that the player has.</summary>
    private void Search(int id, int shown)
    {
        if (shown < from)
        {
            SearchBefore(id, shown);
        }

        SearchAfter(id);
        if (shown >= (next?.Number ?? (clear + 1)))
        {
            BeginAt(shown);
            SearchAfter(id);
        }
    }

    private void SearchAfter(int id)
    {
        while (next is null && player.Find(clear + 1) is { } step)
        {
            if (step.Actor == id)
            {
                next = step;
            }
            else
            {
                clear++;
            }
        }
    }

    /// <summary>A step back: when the steps between are those of others, the next one stays the same.</summary>
    private void SearchBefore(int id, int shown)
    {
        for (var number = shown + 1; number <= from; number++)
        {
            if (player.Find(number) is not { } step || step.Actor == id)
            {
                BeginAt(shown);
                return;
            }
        }

        from = shown;
    }

    private void StopReading()
    {
        reading?.Cancel();
        reading?.Dispose();
        reading = null;
    }

    private async Task ReadAsync(int id, int first, CancellationToken token)
    {
        // Asked before the read: an empty answer from before the end says nothing about the last steps.
        var progress = player.Progress;
        try
        {
            var answer = await source.ReadNextStepAsync(id, first, token);
            token.ThrowIfCancellationRequested();
            if (answer.Items is [{ } step, ..])
            {
                next = step;
            }
            else
            {
                clear = Math.Max(clear, progress.End is null ? answer.Total : Math.Max(answer.Total, progress.Steps));
            }
        }
        catch (ApiException exception) when (!token.IsCancellationRequested)
        {
            Failure = exception;
            failedAt = (player.Shown, player.Progress);
        }

        StopReading();
        reportChange();
    }
}
