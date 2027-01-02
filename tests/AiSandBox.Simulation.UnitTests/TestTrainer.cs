using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The trainer of the unit tests. It learns nothing: the test chooses the actions and what happens at a message. With
/// <see cref="TestModelInputs"/> the actor finds every exit on a map of 10x10 without blocks.
/// </summary>
internal sealed class TestTrainer(StateWatch watch) : ITrainer
{
    /// <summary>A model that <see cref="TestModelLoader"/> refuses.</summary>
    public static readonly byte[] BadModel = [0];

    private readonly Lock gate = new();
    private readonly List<Session> sessions = [];

    public TrainerStatus Status { get; set; } = new(IsReachable: true, IsBusy: false);

    /// <summary>Called for every try to start a training. Returns the exception to throw, null to accept it.</summary>
    public Func<Exception?> OnOpen { get; set; } = () => null;

    /// <summary>Called before <see cref="Status"/> is read for an answer. Can wait.</summary>
    public Func<Task> OnStatus { get; set; } = () => Task.CompletedTask;

    /// <summary>Called when a training closes its session: what it has saved by itself is saved, but its run has not ended.</summary>
    public Func<Task> OnClose { get; set; } = () => Task.CompletedTask;

    public Func<Turn, ActorAction> Choose { get; set; } = GoToExit;

    /// <summary>
    /// Whether a side learns when it has enough decisions, as the real trainer does. The count is all that changes.
    /// </summary>
    public bool Learns { get; set; } = true;

    /// <summary>From the side and its number of the learning, from 1, and the decisions to the figures.</summary>
    public Func<ActorSide, int, int, LearningFigures> GetFigures { get; set; } =
        (_, _, decisions) => new LearningFigures(decisions, 0.5, 0.25);

    /// <summary>Called before the answer to every message. Can throw or wait.</summary>
    public Func<Message, Task> OnMessage { get; set; } = _ => Task.CompletedTask;

    /// <summary>From the number of the stage to its model.</summary>
    public Func<int, byte[]> GetModel { get; set; } = stage => [(byte)stage];

    /// <summary>As <see cref="GetModel"/>, but for each side. Null: they all get the same.</summary>
    public Func<int, ActorSide, byte[]>? GetModelOfSide { get; set; }

    /// <summary>Keeps a copy of every message. Only for short trainings.</summary>
    public bool KeepsMessages { get; set; }

    public IReadOnlyList<Session> Sessions
    {
        get
        {
            lock (gate)
            {
                return [.. sessions];
            }
        }
    }

    public Task UntilOpenedAsync(int count) => watch.UntilAsync(() => Sessions.Count >= count, $"{count} trainings opened");

    public async Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        await OnStatus();
        return Status;
    }

    public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (OnOpen() is { } refusal)
        {
            return Task.FromException<ITrainerSession>(refusal);
        }

        var session = new Session(this, start);
        lock (gate)
        {
            // As the real one: one at a time.
            Assert.IsTrue(sessions.TrueForAll(item => item.IsDisposed), "Two trainings at the same time.");
            sessions.Add(session);
        }

        watch.Pulse();
        return Task.FromResult<ITrainerSession>(session);
    }

    /// <summary>All open sessions are closed. The end of a training is saved a moment before.</summary>
    public Task UntilClosedAsync() => watch.UntilAsync(() => Sessions.All(session => session.IsDisposed), "no session is open");

    /// <summary>Straight to the exit, or towards the middle of a 10x10 map while it is too far away.</summary>
    public static ActorAction GoToExit(Turn turn) => TestModelInputs.GetWayToExit(turn.Input.Span);

    /// <summary>Holds back the answer to the first message that matches. The end of the training ends the waiting.</summary>
    public HeldAccess Hold(Func<Message, bool> matches)
    {
        var held = new HeldAccess();
        var isTaken = 0;
        OnMessage = async message =>
        {
            if (matches(message) && Interlocked.Exchange(ref isTaken, 1) == 0
                && await held.WaitAsync().WaitAsync(message.CancellationToken) is { } failure)
            {
                throw failure;
            }
        };
        return held;
    }

    /// <summary>One action to choose.</summary>
    /// <param name="Episode">From 1 through the whole training, in the order in which the episodes start.
    /// Without those that have ended before a side that learns had a turn.</param>
    public readonly record struct Turn(int Stage, int Game, int Episode, DecidingActor Actor)
    {
        public ReadOnlyMemory<float> Input => Actor.Input;
    }

    /// <param name="Stage">From 1.</param>
    /// <param name="Number">From 0 in every stage: the first one has only deciders.</param>
    /// <param name="Completed">This and the other array are empty unless the trainer keeps the messages.</param>
    public sealed record Message(
        int Stage,
        int Number,
        bool FinishesStage,
        CompletedDecision[] Completed,
        DecidingActor[] Deciders,
        CancellationToken CancellationToken);

    private void Pulse() => watch.Pulse();

    public sealed class Session(TestTrainer trainer, TrainerStart start) : ITrainerSession
    {
        private readonly List<TrainerStage> stages = [];
        private readonly List<Message> messages = [];
        private int[] episodes = [];
        private readonly Dictionary<(int Game, ActorId Actor), ActorSide> open = [];
        private readonly Dictionary<ActorSide, int> learnings = start.Sides.ToDictionary(side => side.Side, _ => 0);
        private readonly Dictionary<ActorSide, int> collected = start.Sides.ToDictionary(side => side.Side, _ => 0);
        private int lastEpisode;
        private int number;

        /// <summary>When the sides take turns: all learnings until now, which say whose turn it is.</summary>
        private int allLearnings;

        public TrainerStart Request => start;

        public TrainerStarted Start { get; } = new(
            new Dictionary<string, string> { ["batch_size"] = "256" },
            new Dictionary<string, string> { ["torch"] = "2.16.0" });

        public IReadOnlyList<TrainerStage> Stages => stages;

        public IReadOnlyList<Message> Messages => messages;

        public bool IsDisposed { get; private set; }

        public async Task<TrainerActions> StartStageAsync(
            TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken)
        {
            stages.Add(stage);
            open.Clear();
            foreach (var side in start.Sides)
            {
                collected[side.Side] = 0;
            }

            number = 0;
            episodes = [.. Enumerable.Range(0, stage.Games).Select(_ => ++lastEpisode)];
            await AcceptAsync(new TrainerStep([], deciders), finishesStage: false, cancellationToken);
            return ChooseAll(deciders, new Dictionary<ActorSide, LearningFigures>());
        }

        public async Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
        {
            CountEnds(gameSteps);
            await AcceptAsync(gameSteps, finishesStage: false, cancellationToken);
            var learned = Learn(stages[^1].RolloutDecisions);
            return ChooseAll(gameSteps.Deciders, learned);
        }

        public async Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
        {
            CountEnds(gameSteps);
            await AcceptAsync(gameSteps, finishesStage: true, cancellationToken);
            var learned = Learn(stages[^1].MinLastDecisions);
            return new TrainerModels(
                start.Sides.ToDictionary(
                    side => side.Side,
                    side => trainer.GetModelOfSide?.Invoke(stages.Count, side.Side) ?? trainer.GetModel(stages.Count)),
                GetLearnings(),
                learned);
        }

        public async ValueTask DisposeAsync()
        {
            IsDisposed = true;
            trainer.Pulse();
            await trainer.OnClose();
        }

        private void CountEnds(TrainerStep step)
        {
            foreach (var game in step.Completed.Where(decision => decision.Ended).Select(decision => decision.Game).Distinct())
            {
                episodes[game] = ++lastEpisode;
            }
        }

        private async Task AcceptAsync(TrainerStep step, bool finishesStage, CancellationToken cancellationToken)
        {
            Assert.IsFalse(IsDisposed);
            cancellationToken.ThrowIfCancellationRequested();
            Check(step);
            var message = trainer.KeepsMessages
                ? new Message(
                    stages.Count,
                    number,
                    finishesStage,
                    [.. step.Completed],
                    [.. step.Deciders.Select(actor => actor with { Input = actor.Input.ToArray() })],
                    cancellationToken)
                : new Message(stages.Count, number, finishesStage, [], [], cancellationToken);
            number++;
            if (trainer.KeepsMessages)
            {
                messages.Add(message);
            }

            await trainer.OnMessage(message);
        }

        private TrainerActions ChooseAll(
            IReadOnlyList<DecidingActor> deciders, IReadOnlyDictionary<ActorSide, LearningFigures> learned) => new(
            [.. deciders.Select(actor => trainer.Choose(new Turn(stages.Count, actor.Game, episodes[actor.Game], actor)))],
            GetLearnings(),
            learned);

        private Dictionary<ActorSide, int> GetLearnings() => new(learnings);

        private Dictionary<ActorSide, LearningFigures> Learn(int needed)
        {
            var learned = new Dictionary<ActorSide, LearningFigures>();
            if (start.LearningsPerPhase > 0)
            {
                foreach (var waiting in start.Sides.Select(item => item.Side).Where(side => side != LearnerNow))
                {
                    collected[waiting] = 0;
                }
            }

            foreach (var side in start.Sides.Select(item => item.Side).Where(side => trainer.Learns && collected[side] >= needed))
            {
                learnings[side]++;
                allLearnings++;
                learned.Add(side, trainer.GetFigures(side, learnings[side], collected[side]));
                collected[side] = 0;
            }

            return learned;
        }

        private ActorSide LearnerNow => start.Sides[allLearnings / start.LearningsPerPhase % start.Sides.Count].Side;

        /// <summary>The rules of a message that the real trainer relies on.</summary>
        private void Check(TrainerStep step)
        {
            foreach (var decision in step.Completed)
            {
                Assert.IsTrue(
                    open.Remove((decision.Game, decision.ActorId), out var side), "Only a decision that is open is completed.");
                collected[side]++;
                Assert.IsTrue(
                    decision.Ended || IsDecider(step, decision.Game, decision.ActorId), "It is completed when the actor decides again.");
            }

            foreach (var game in step.Completed.Where(decision => decision.Ended).Select(decision => decision.Game).Distinct())
            {
                Assert.IsFalse(open.Keys.Any(item => item.Game == game), "An ended episode has no open decision.");
            }

            foreach (var actor in step.Deciders)
            {
                Assert.IsTrue(learnings.ContainsKey(actor.Side), "Only sides that learn are asked.");
                Assert.IsTrue(open.TryAdd((actor.Game, actor.ActorId), actor.Side), "The last decision is completed first.");
            }
        }

        private static bool IsDecider(TrainerStep step, int game, ActorId actor)
        {
            foreach (var decider in step.Deciders)
            {
                if (decider.Game == game && decider.ActorId == actor)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

/// <summary>
/// Position, steps left in the turn, the way to the exit in x and y (0 when it is not visible), and how many inputs the episode
/// has had.
/// </summary>
internal sealed class TestModelInputs : IModelInputs
{
    public const int Size = 6;

    public int GetSize(int version, int visionRadius) => Size;

    public IModelInput StartEpisode(int version, ActorSide side, int visionRadius, int actorSpeed) => new Input();

    public static ActorAction GetWayToExit(ReadOnlySpan<float> input)
    {
        var isVisible = input[3] != 0 || input[4] != 0;
        var x = isVisible ? input[3] : 5 - input[0];
        var y = isVisible ? input[4] : 5 - input[1];
        return (Math.Sign(x), Math.Sign(y)) switch
        {
            (0, 1) => ActorAction.Up,
            (0, -1) => ActorAction.Down,
            (-1, 0) => ActorAction.Left,
            (1, 0) => ActorAction.Right,
            (-1, 1) => ActorAction.UpLeft,
            (1, 1) => ActorAction.UpRight,
            (-1, -1) => ActorAction.DownLeft,
            (1, -1) => ActorAction.DownRight,
            _ => ActorAction.Stay,
        };
    }

    private sealed class Input : IModelInput
    {
        private int count;

        public void Write(Observation observation, Span<float> input)
        {
            var (x, y) = (observation.Position.X, observation.Position.Y);
            var exit = observation.VisibleCells
                .Where(cell => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit))
                .Select(cell => (X: cell.Position.X - x, Y: cell.Position.Y - y))
                .SingleOrDefault();
            input[0] = x;
            input[1] = y;
            input[2] = observation.StepsLeftInTurn;
            input[3] = exit.X;
            input[4] = exit.Y;
            input[5] = ++count;
        }
    }
}

/// <summary>Knows which models are loaded, and refuses <see cref="TestTrainer.BadModel"/>.</summary>
internal sealed class TestModelLoader(StateWatch watch) : ITrainedModelLoader
{
    private int loaded;

    /// <summary>Models that are not disposed yet.</summary>
    public int Loaded => Volatile.Read(ref loaded);

    public Task UntilDisposedAsync() => watch.UntilAsync(() => Loaded == 0, "no model is loaded");

    public ITrainedModel Load(TrainedModelFile file)
    {
        if (file.Onnx.SequenceEqual(TestTrainer.BadModel))
        {
            throw new ModelUnreadableException("planned");
        }

        Interlocked.Increment(ref loaded);
        return new Model(this, file.VisionRadius);
    }

    private void Pulse() => watch.Pulse();

    private sealed class Model(TestModelLoader loader, int visionRadius) : ITrainedModel
    {
        public int VisionRadius => visionRadius;

        public void Dispose()
        {
            Interlocked.Decrement(ref loader.loaded);
            loader.Pulse();
        }
    }
}
