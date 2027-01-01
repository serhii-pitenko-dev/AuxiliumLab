using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// Shows an episode step by step: the map and the trail at the shown step, whatever the way to it was. It keeps the steps near
/// the shown one and reads the others when it needs them. An answer for a place that was left meanwhile is dropped.
/// </summary>
public sealed class EpisodePlayer : IDisposable
{
    /// <summary>The most steps of one request.</summary>
    internal const int PieceSize = 100;

    /// <summary>
    /// The steps that are read before the one that a jump goes to. At least a turn, which has at most 10, for the trail; the
    /// others are for stepping back and for the journal.
    /// </summary>
    internal const int StepsBeforeJump = 30;

    /// <summary>More steps are read when fewer than this are left in the direction of the move.</summary>
    internal const int ReadBelow = 20;

    /// <summary>The time until Host is asked again for something that it has not played yet.</summary>
    internal static readonly TimeSpan HostDelay = TimeSpan.FromSeconds(0.5);

    /// <summary>The browser needs a moment to draw, also at the highest speed.</summary>
    private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(1);

    /// <summary>A player that is later than this does not hurry to catch up.</summary>
    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(0.25);

    private readonly IEpisodeSource source;
    private readonly TimeProvider time;
    private readonly Action<Exception> reportFault;
    private readonly StepWindow window = new();

    /// <summary>The zero of <see cref="Now"/>.</summary>
    private readonly long created;

    /// <summary>For all reads of the current place. A jump to another one cancels it.</summary>
    private CancellationTokenSource place = new();

    /// <summary>Null while the player does not play.</summary>
    private CancellationTokenSource? playing;

    /// <summary>
    /// The initial state. No step has what the actor sees in it, so it is kept once it was read. Null until then: a jump can
    /// have overtaken the first read.
    /// </summary>
    private EpisodeMap? initial;

    private bool isClosed;
    private bool isReadingNext;
    private bool isReadingPrevious;
    private int? stepsPerSecond = 5;
    private TimeSpan pauseBetweenTurns;

    /// <summary>When the wait for the next step began: when the shown one was due.</summary>
    private TimeSpan waitBegin;

    /// <param name="source">The episode.</param>
    /// <param name="progress">What is known about it now.</param>
    /// <param name="time">The clock.</param>
    /// <param name="reportFault">Gets a fault of the program in a task that nobody awaits.</param>
    internal EpisodePlayer(
        IEpisodeSource source, EpisodeProgress progress, TimeProvider time, Action<Exception> reportFault)
    {
        this.source = source;
        this.time = time;
        this.reportFault = reportFault;
        created = time.GetTimestamp();
        Progress = progress;
        Journal = new Journal(this, source);
        NextMove = new NextMove(this, source, () => Changed?.Invoke());

        // Before everybody who shows it.
        Changed += NextMove.Update;
    }

    /// <summary>Something that is shown has changed.</summary>
    internal event Action? Changed;

    /// <summary>After <see cref="Shown"/>. Null until the first one has been read.</summary>
    internal EpisodeMap? Map { get; private set; }

    /// <summary>The number of the shown step, 0 for the initial state.</summary>
    internal int Shown { get; private set; }

    /// <summary>Of the shown step. Null for the initial state.</summary>
    internal ViewedStepDto? ShownStep => window.Find(Shown);

    internal Trail Trail { get; private set; } = Trail.Empty;

    /// <summary>The step whose map is being read. Until then the old one is shown.</summary>
    internal int? Target { get; private set; }

    internal EpisodeProgress Progress { get; private set; }

    /// <summary>The shown step is the last one of an episode that has ended.</summary>
    internal bool IsAtEnd => Progress.End is not null && Shown >= Progress.Steps;

    /// <summary>The live run ended before it had an initial state.</summary>
    internal bool HasNoMap { get; private set; }

    /// <summary>Why the last read was refused. What was read before can still be shown.</summary>
    internal ApiException? Failure { get; private set; }

    internal bool IsPlaying => playing is not null;

    internal bool CanStepBack => (Target ?? Shown) > 0;

    internal bool CanStepForward => (Target ?? Shown) < Progress.Steps;

    internal Journal Journal { get; }

    /// <summary>Of the chosen actor.</summary>
    internal NextMove NextMove { get; }

    /// <summary>The hero first, then the enemies by their numbers. Empty until the first map has been read.</summary>
    internal IReadOnlyList<ViewedActorDto> Actors { get; private set; } = [];

    /// <summary>Whose journal and next move are shown.</summary>
    internal ActorChoice Choice { get; private set; } = ActorChoice.Hero;

    /// <summary>Null for <see cref="ActorChoice.All"/>, and until the first map has been read.</summary>
    internal ViewedActorDto? ChosenActor => Actors.FirstOrDefault(actor => ActorChoice.Of(actor) == Choice);

    /// <summary>Grows with every <see cref="GoToAsync"/>.</summary>
    internal int Jumps { get; private set; }

    /// <summary>The number of steps that are kept.</summary>
    internal int KeptSteps => window.Count;

    /// <summary>1 to 50, or null: as fast as possible.</summary>
    internal int? StepsPerSecond
    {
        get => stepsPerSecond;
        set
        {
            if (stepsPerSecond != value)
            {
                stepsPerSecond = value;
                WaitAgain();
            }
        }
    }

    /// <summary>
    /// The wait after the last step of a turn, when it is longer than the time of a step: a short one never makes the turns
    /// faster than none. It has no effect with <em>as fast as possible</em>.
    /// </summary>
    internal TimeSpan PauseBetweenTurns
    {
        get => pauseBetweenTurns;
        set
        {
            if (pauseBetweenTurns != value)
            {
                pauseBetweenTurns = value;
                WaitAgain();
            }
        }
    }

    private TimeSpan Now => time.GetElapsedTime(created);

    public void Dispose()
    {
        Pause();
        isClosed = true;
        place.Cancel();
        place.Dispose();
        Journal.Dispose();
        NextMove.Dispose();
    }

    /// <summary>Another actor is chosen. Whatever is still being read for the one before is dropped.</summary>
    internal void Choose(ActorChoice choice)
    {
        if (!isClosed && Choice != choice)
        {
            Choice = choice;
            Journal.DropActor();
            Changed?.Invoke();
        }
    }

    /// <summary>Shows the initial state.</summary>
    internal Task OpenAsync() => ShowAsync(0);

    /// <summary>Shows a step. When the player plays, it goes on from there.</summary>
    internal Task GoToAsync(int step)
    {
        Jumps++;
        return ShowAsync(step);
    }

    /// <summary>Pauses. While a jump is running, the step is taken from where it goes to.</summary>
    internal Task StepBackAsync()
    {
        Pause();
        return CanStepBack ? ShowAsync((Target ?? Shown) - 1) : Task.CompletedTask;
    }

    /// <inheritdoc cref="StepBackAsync"/>
    internal Task StepForwardAsync()
    {
        Pause();
        return CanStepForward ? ShowAsync((Target ?? Shown) + 1) : Task.CompletedTask;
    }

    /// <summary>
    /// Plays up to the end. At the last step that Host has played it waits for more, as long as the live run has not ended.
    /// </summary>
    internal void Play()
    {
        if (IsPlaying || IsAtEnd)
        {
            return;
        }

        playing = new CancellationTokenSource();
        BeginWait();
        ReadNext();
        Changed?.Invoke();
    }

    internal void Pause()
    {
        if (playing is null)
        {
            return;
        }

        playing.Cancel();
        playing.Dispose();
        playing = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Takes how far the episode is, also from somebody else who has asked for it. An older answer changes nothing.
    /// </summary>
    internal void Report(EpisodeProgress progress)
    {
        if (Progress.End is not null || (progress.End is null && progress.Steps <= Progress.Steps))
        {
            return;
        }

        Progress = progress;
        if (Target is null && IsAtEnd)
        {
            // Host has ended without a step after the shown one.
            Pause();
        }

        Changed?.Invoke();
    }

    /// <summary>A read was refused, for example because the episode no longer exists.</summary>
    internal void Fail(ApiException exception)
    {
        if (isClosed)
        {
            return;
        }

        Leave();
        Failure = exception;
        Pause();
        Changed?.Invoke();
    }

    /// <summary>A kept step, null when it has to be read.</summary>
    internal ViewedStepDto? Find(int number) => window.Find(number);

    /// <summary>Moves over the kept steps, or reads the map and the steps around it.</summary>
    private Task ShowAsync(int step)
    {
        if (Map is not null && window.HasTurnUpTo(step) && (step > 0 || initial is not null))
        {
            if (Target is not null)
            {
                Leave();
            }

            var isBack = step < Shown;
            MoveTo(step);
            BeginWait();
            if (isBack)
            {
                ReadPrevious();
            }

            ReadNext();
            return Task.CompletedTask;
        }

        Leave();
        Target = step;
        Failure = null;
        WaitAgain();
        Changed?.Invoke();
        return RunAsync(token => JumpAsync(step, token), place.Token);
    }

    /// <summary>Drops the reads that are running.</summary>
    private void Leave()
    {
        place.Cancel();
        place.Dispose();
        place = new CancellationTokenSource();
        Target = null;
        isReadingNext = false;
        isReadingPrevious = false;
    }

    private async Task JumpAsync(int step, CancellationToken token)
    {
        var first = Math.Max(1, step - StepsBeforeJump);
        var mapRead = ReadMapAsync(step, token);
        var stepsRead = source.ReadStepsAsync(first, PieceSize, token);
        await Task.WhenAll(mapRead, stepsRead);
        token.ThrowIfCancellationRequested();

        var map = await mapRead;
        var steps = await stepsRead;
        Report(new EpisodeProgress(steps.Total, End: null));
        HasNoMap = map is null;
        Target = null;
        if (map is not null)
        {
            Map = EpisodeMap.From(map);
            Actors = map.Actors;
            if (step == 0)
            {
                initial = Map;
            }

            Shown = step;
            window.Replace(first, steps.Items);
            Trail = Trail.From(window.GetTurnUpTo(step));
        }

        if (IsAtEnd)
        {
            Pause();
        }

        BeginWait();
        ReadNext();
        Changed?.Invoke();
    }

    /// <summary>
    /// Waits for the initial state while Host is still making it. Null when the live run ended without one.
    /// </summary>
    private async Task<ViewedMapDto?> ReadMapAsync(int step, CancellationToken token)
    {
        while (true)
        {
            // Asked before the read: a map that was not there after the end will never be.
            var hasEnded = Progress.End is not null;
            try
            {
                return await source.ReadMapAsync(step, token);
            }
            catch (ApiException exception) when (step == 0 && exception.Code == ErrorCodes.StepNotPlayed)
            {
                if (hasEnded)
                {
                    return null;
                }
            }

            await Task.Delay(HostDelay, time, token);
            await ReadProgressAsync(token);
        }
    }

    private void MoveTo(int step)
    {
        var moves = new List<(int Id, PositionDto To)>();
        var newlySeen = new List<CellRunDto>();
        var isBack = step < Shown;
        while (Shown < step)
        {
            Shown++;
            newlySeen.AddRange(window[Shown].NewlySeen ?? []);
            moves.AddRange(window[Shown].Changes.Select(change => (change.Id, change.To)));
        }

        while (Shown > step)
        {
            newlySeen.AddRange(window[Shown].NewlySeen ?? []);
            moves.AddRange(window[Shown].Changes.Select(change => (change.Id, change.From)));
            Shown--;
        }

        if (step == 0)
        {
            Map = initial!;
        }
        else
        {
            var explored = isBack ? Map!.Explored?.Without(newlySeen) : Map!.Explored?.With(newlySeen);
            Map = Map!.Move(moves, window[step].Visible, explored, window[step].EnemyView);
        }

        Trail = Trail.From(window.GetTurnUpTo(step));
        if (IsAtEnd)
        {
            Pause();
        }

        Changed?.Invoke();
    }

    /// <summary>Another step is shown, or playing begins: the wait for the next step begins now.</summary>
    private void BeginWait()
    {
        waitBegin = Now;
        WaitAgain();
    }

    /// <summary>
    /// What the player waits for has changed: the next step, or the time until it. The wait still counts from its begin.
    /// </summary>
    private void WaitAgain()
    {
        if (playing is null)
        {
            return;
        }

        playing.Cancel();
        playing.Dispose();
        playing = new CancellationTokenSource();
        _ = RunAsync(PlayAsync, playing.Token);
    }

    /// <summary>
    /// Makes the steps, each when it is due. Whatever changes the next step or its time has to call <see cref="WaitAgain"/>.
    /// </summary>
    private async Task PlayAsync(CancellationToken token)
    {
        // The first step can be late only because it was not there or had another wait: that is nothing to catch up with.
        var longestDelay = TimeSpan.Zero;
        while (true)
        {
            if (GetWait() is not { } wait)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, time, token);
                continue;
            }

            var due = waitBegin + wait;
            var now = Now;
            if (now - due > longestDelay)
            {
                due = now;
            }

            await Task.Delay(due - now > ShortestWait ? due - now : ShortestWait, time, token);
            // The end of the delay can come just before the cancellation.
            token.ThrowIfCancellationRequested();
            waitBegin = due;
            longestDelay = LongestDelay;
            MoveTo(Shown + 1);
            ReadNext();
        }
    }

    /// <summary>The time between the shown step and the next one. Null while the next one is not there.</summary>
    private TimeSpan? GetWait()
    {
        if (Target is not null || window.Find(Shown + 1) is not { } next)
        {
            return null;
        }

        if (stepsPerSecond is not { } speed)
        {
            return TimeSpan.Zero;
        }

        var timeOfAStep = TimeSpan.FromSeconds(1.0 / speed);
        var isNewTurn = ShownStep is { } shown && shown.Turn != next.Turn;
        return isNewTurn && pauseBetweenTurns > timeOfAStep ? pauseBetweenTurns : timeOfAStep;
    }

    private bool NeedsNext() =>
        Map is not null
        && window.Last - Shown < ReadBelow
        && (window.Last < Progress.Steps || (IsPlaying && Progress.End is null));

    private void ReadNext()
    {
        if (!isReadingNext && Target is null && NeedsNext())
        {
            isReadingNext = true;
            _ = RunAsync(ReadNextAsync, place.Token);
        }
    }

    private async Task ReadNextAsync(CancellationToken token)
    {
        while (NeedsNext())
        {
            var first = window.Last + 1;
            var steps = await source.ReadStepsAsync(first, PieceSize, token);
            token.ThrowIfCancellationRequested();
            if (window.Last + 1 != first)
            {
                // Steps of the end were dropped meanwhile, because the user has stepped back far.
                continue;
            }

            var isWaitedFor = Shown == window.Last && steps.Items.Count > 0;
            window.Append(steps.Items, Shown);
            if (isWaitedFor)
            {
                WaitAgain();
            }

            Report(new EpisodeProgress(steps.Total, End: null));
            if (steps.Items.Count < PieceSize && NeedsNext())
            {
                // Host has not played further. It is asked for both again, so the end is not seen later than the last step.
                await Task.Delay(HostDelay, time, token);
                if (NeedsNext() && Progress.End is null)
                {
                    await ReadProgressAsync(token);
                }
            }
        }

        isReadingNext = false;
    }

    private async Task ReadProgressAsync(CancellationToken token)
    {
        var progress = await source.ReadProgressAsync(token);
        token.ThrowIfCancellationRequested();
        Report(progress);
    }

    private void ReadPrevious()
    {
        if (!isReadingPrevious && window.First > 1 && Shown - window.First < ReadBelow)
        {
            isReadingPrevious = true;
            _ = RunAsync(ReadPreviousAsync, place.Token);
        }
    }

    private async Task ReadPreviousAsync(CancellationToken token)
    {
        var last = window.First - 1;
        var first = Math.Max(1, last - PieceSize + 1);
        var steps = await source.ReadStepsAsync(first, last - first + 1, token);
        token.ThrowIfCancellationRequested();
        if (window.First - 1 == last)
        {
            window.Prepend(steps.Items, Shown);
        }

        isReadingPrevious = false;
    }

    /// <summary>Ends without a word when the token was cancelled, also when the read did not obey it.</summary>
    internal async Task RunAsync(Func<CancellationToken, Task> work, CancellationToken token)
    {
        try
        {
            await work(token);
        }
        catch (Exception exception) when (token.IsCancellationRequested && exception is OperationCanceledException or ApiException)
        {
        }
        catch (ApiException exception)
        {
            Fail(exception);
        }
        catch (Exception exception)
        {
            reportFault(exception);
        }
    }
}
