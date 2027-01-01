using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.Features.Sandbox.Run;

/// <summary>The live run that the page shows: how far Host is, and the player, which follows at its own pace.</summary>
public sealed class ShownLiveRun : IDisposable
{
    /// <param name="state">What is known about it now.</param>
    /// <param name="createPlayer">Gets the source, with the method that takes what the player reads.</param>
    internal ShownLiveRun(LiveRunDto state, Func<Action<LiveRunDto>, EpisodeProgress, EpisodePlayer> createPlayer)
    {
        State = state;
        Player = createPlayer(Accept, GetProgress(state));
    }

    /// <summary>As Host said last.</summary>
    internal LiveRunDto State { get; private set; }

    internal EpisodePlayer Player { get; }

    /// <summary>Host does not keep it any more. What the browser has can still be looked at.</summary>
    internal bool IsGone { get; private set; }

    /// <summary>The series that a save has created.</summary>
    internal long? SavedAs { get; set; }

    internal bool IsStopping { get; set; }

    internal bool IsSaving { get; set; }

    /// <summary>The cancel waits for its answer.</summary>
    internal bool IsCancelling { get; set; }

    /// <summary>
    /// The user has cancelled it, but Host has not confirmed it. When it is gone later, that is what the user wanted.
    /// </summary>
    internal bool IsGivenUp { get; set; }

    internal bool IsRunning => !IsGone && State.State == LiveRunStates.Running;

    internal bool CanSave =>
        !IsGone && State.State == LiveRunStates.Completed && !IsSaveLostWithModel;

    /// <summary>
    /// The saved series would need the model. One that was saved before stays as it is, and a save answers with it.
    /// </summary>
    internal bool IsSaveLostWithModel => (State.ModelDeleted || State.Enemies.ModelDeleted) && SavedAs is null;

    public void Dispose() => Player.Dispose();

    internal static EpisodeProgress GetProgress(LiveRunDto liveRun) => new(
        liveRun.AllSteps,
        liveRun.State == LiveRunStates.Running
            ? null
            : new EpisodeEnd(
                liveRun.Turns ?? 0, liveRun.Outcome, liveRun.Failure, liveRun.CaughtBy, HeroSteps: liveRun.Steps));

    /// <summary>The state of a live run that Host has just started.</summary>
    /// <param name="start">With all its settings.</param>
    /// <param name="started">The answer.</param>
    /// <param name="modelName">Of the model of the hero, null when it has none or its name is not known.</param>
    /// <param name="enemyModelName">The same for the enemies.</param>
    internal static LiveRunDto CreateState(
        StartLiveRunDto start, LiveRunStartedDto started, string? modelName, string? enemyModelName) => new()
    {
        Id = started.Id,
        State = LiveRunStates.Running,
        Width = start.Width!.Value,
        Height = start.Height!.Value,
        BlockSharePercent = start.BlockSharePercent!.Value,
        MaxTurns = start.MaxTurns!.Value,
        ActorSpeed = start.ActorSpeed!.Value,
        VisionRadius = start.VisionRadius!.Value,
        Brain = start.Brain!,
        ModelId = start.ModelId,
        ModelName = modelName,
        ModelDeleted = false,
        // Without enemies the other values have no meaning. The first answer of Host has its defaults.
        Enemies = new EnemiesDto
        {
            Way = start.Enemies?.Way ?? nameof(EnemyWay.FixedNumber),
            Value = start.Enemies?.Value,
            Count = EnemyAmounts.Get(start.Enemies).GetCount(start.Width!.Value, start.Height!.Value),
            Distance = start.Enemies?.Distance,
            Speed = start.Enemies?.Speed ?? 0,
            VisionRadius = start.Enemies?.VisionRadius ?? 0,
            Brain = start.Enemies?.Brain ?? "",
            ModelId = start.Enemies?.ModelId,
            ModelName = enemyModelName,
        },
        Seed = started.Seed,
        Steps = 0,
        AllSteps = 0,
        Turns = null,
        Outcome = null,
        CaughtBy = null,
        Failure = null,
    };

    /// <summary>The page and the player both read the state, so an older answer can come after a newer one.</summary>
    internal void Accept(LiveRunDto state)
    {
        if (state.Id != State.Id)
        {
            return;
        }

        // Also after the end, and it never comes back.
        var isModelDeleted = State.ModelDeleted || state.ModelDeleted;
        var isEnemyModelDeleted = State.Enemies.ModelDeleted || state.Enemies.ModelDeleted;
        var isOlder = state.State == LiveRunStates.Running && state.AllSteps < State.AllSteps;
        if (State.State == LiveRunStates.Running && !isOlder)
        {
            State = state;
            Player.Report(GetProgress(state));
        }

        State = State with
        {
            ModelDeleted = isModelDeleted,
            Enemies = State.Enemies with { ModelDeleted = isEnemyModelDeleted },
        };
    }

    internal void MarkGone(ApiException exception)
    {
        IsGone = true;
        Player.Fail(exception);
    }
}
