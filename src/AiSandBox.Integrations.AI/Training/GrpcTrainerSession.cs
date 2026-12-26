using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;
using Google.Protobuf;
using Google.Protobuf.Collections;
using Grpc.Core;

namespace AiSandBox.Integrations.AI.Training;

/// <summary>One call of <c>Train</c>: every message to the trainer has one answer, with signs of life before it.</summary>
internal sealed class GrpcTrainerSession : ITrainerSession
{
    /// <summary>How long the trainer can send nothing at all while an answer is awaited.</summary>
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromMinutes(2);

    /// <summary>For the end of a call after the last model. The trainer has nothing to do any more.</summary>
    private static readonly TimeSpan EndLimit = TimeSpan.FromSeconds(5);

    private readonly AsyncDuplexStreamingCall<HostMessage, TrainerMessage> call;
    private readonly TimeProvider timeProvider;

    /// <summary>The sides that learn. Every answer has something for each of them.</summary>
    private readonly ActorSide[] sides;

    /// <summary>Of every side, as the last answer had them.</summary>
    private Dictionary<ActorSide, int> learnings;

    /// <summary>The trainer has sent something, so it was there and has taken this training.</summary>
    private bool wasReached;

    /// <summary>The model of a stage was the last message: the training can end here without a cancel.</summary>
    private bool canEnd;

    private bool disposed;

    private GrpcTrainerSession(
        AsyncDuplexStreamingCall<HostMessage, TrainerMessage> call, IEnumerable<ActorSide> sides, TimeProvider timeProvider)
    {
        this.call = call;
        this.sides = [.. sides];
        learnings = this.sides.ToDictionary(side => side, _ => 0);
        this.timeProvider = timeProvider;
    }

    public TrainerStarted Start { get; private set; } = null!;

    public static async Task<GrpcTrainerSession> OpenAsync(
        Trainer.TrainerClient client, TrainerStart start, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var session = new GrpcTrainerSession(
            client.Train(cancellationToken: CancellationToken.None), start.Sides.Select(item => item.Side), timeProvider);
        try
        {
            var message = new StartTraining
            {
                Seed = start.Seed,
                InputVersion = start.InputVersion,
                LearningsPerPhase = start.LearningsPerPhase,
            };
            message.Sides.AddRange(start.Sides.Select(
                item => new Aisandbox.Training.V1.LearningSide { Side = ToMessage(item.Side), InputSize = item.InputSize }));
            var answer = await session.ExchangeAsync(
                new HostMessage { StartTraining = message }, TrainerMessage.MessageOneofCase.Started, cancellationToken);
            session.Start = new TrainerStarted(
                new Dictionary<string, string>(answer.Started.LearningParameters),
                new Dictionary<string, string>(answer.Started.Versions));
            return session;
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    public async Task<TrainerActions> StartStageAsync(
        TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken)
    {
        var message = new StartStage
        {
            Games = stage.Games,
            RolloutDecisions = stage.RolloutDecisions,
            MinLastDecisions = stage.MinLastDecisions,
        };
        AddDeciders(message.Deciders, deciders);
        return await GetActionsAsync(new HostMessage { StartStage = message }, deciders.Count, cancellationToken);
    }

    public async Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
        await GetActionsAsync(
            new HostMessage { Step = ToMessage(gameSteps, finishStage: false) }, gameSteps.Deciders.Count, cancellationToken);

    public async Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
    {
        var answer = await ExchangeAsync(
            new HostMessage { Step = ToMessage(gameSteps, finishStage: true) },
            TrainerMessage.MessageOneofCase.StageModels,
            cancellationToken);
        var models = ToDictionary(
            answer.StageModels.Models, model => model.Side, model => model.Onnx.ToByteArray(), "models");
        var learned = TakeLearnings(answer.StageModels.Learnings);
        var result = new TrainerModels(models, learnings, learned);
        canEnd = true;
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (canEnd)
        {
            await EndAsync();
        }

        // Cancels the call unless it has ended.
        call.Dispose();
    }

    private static Step ToMessage(TrainerStep gameSteps, bool finishStage)
    {
        var message = new Step { FinishStage = finishStage };
        foreach (var decision in gameSteps.Completed)
        {
            message.Completed.Add(new Completed
            {
                Game = decision.Game, Actor = decision.ActorId.Value, Reward = decision.Reward, Ended = decision.Ended,
            });
        }

        AddDeciders(message.Deciders, gameSteps.Deciders);
        return message;
    }

    private static void AddDeciders(RepeatedField<Decider> message, IReadOnlyList<DecidingActor> deciders)
    {
        foreach (var actor in deciders)
        {
            var decider = new Decider { Game = actor.Game, Actor = actor.ActorId.Value, Side = ToMessage(actor.Side) };
            decider.Input.AddRange(actor.Input.Span);
            message.Add(decider);
        }
    }

    private static Side ToMessage(ActorSide side) => side switch
    {
        ActorSide.Hero => Side.Hero,
        ActorSide.Enemy => Side.Enemy,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown side."),
    };

    private async Task<TrainerActions> GetActionsAsync(HostMessage message, int deciders, CancellationToken cancellationToken)
    {
        var answer = await ExchangeAsync(message, TrainerMessage.MessageOneofCase.Actions, cancellationToken);
        var actions = answer.Actions.Actions_.Select(action => (ActorAction)action).ToArray();
        if (actions.Length != deciders || !Array.TrueForAll(actions, Enum.IsDefined))
        {
            throw new TrainerFailedException($"it sent the actions {answer.Actions.Actions_} for {deciders} decisions");
        }

        var learned = TakeLearnings(answer.Actions.Learnings);
        return new TrainerActions(actions, learnings, learned);
    }

    /// <summary>Remembers the numbers of learnings and returns the figures of the sides that have learned with this answer.</summary>
    /// <exception cref="TrainerFailedException">
    /// A number and its figures do not fit: they are there exactly when the number is higher by 1 than in the answer before.
    /// </exception>
    private Dictionary<ActorSide, LearningFigures> TakeLearnings(RepeatedField<Learnings> answer)
    {
        var items = ToDictionary(answer, item => item.Side, item => item, "numbers of learnings");
        var learned = new Dictionary<ActorSide, LearningFigures>();
        foreach (var (side, item) in items)
        {
            if (item.Count - (long)learnings[side] != (item.Learned is null ? 0 : 1) || !IsValid(item.Learned))
            {
                throw new TrainerFailedException($"it sent the learnings {item} after {learnings[side]}");
            }

            if (item.Learned is { } figures)
            {
                learned.Add(side, new LearningFigures(
                    figures.Decisions,
                    figures.HasRandomness ? figures.Randomness : null,
                    figures.HasPrediction ? figures.Prediction : null));
            }
        }

        learnings = items.ToDictionary(item => item.Key, item => item.Value.Count);
        return learned;
    }

    /// <summary>A figure that was not sent is 0 here.</summary>
    private static bool IsValid(Learned? figures) => figures is null
        || (figures.Decisions >= 1 && double.IsFinite(figures.Randomness) && double.IsFinite(figures.Prediction));

    /// <exception cref="TrainerFailedException">A learning side is missing, or there is one too many.</exception>
    private Dictionary<ActorSide, TValue> ToDictionary<TItem, TValue>(
        RepeatedField<TItem> items, Func<TItem, Side> getSide, Func<TItem, TValue> getValue, string name)
    {
        var values = new Dictionary<ActorSide, TValue>();
        foreach (var side in sides)
        {
            var wanted = ToMessage(side);
            if (items.Count != sides.Length || items.Count(item => getSide(item) == wanted) != 1)
            {
                throw new TrainerFailedException(
                    $"it sent {name} of [{string.Join(", ", items.Select(getSide))}] for [{string.Join(", ", sides)}]");
            }

            values.Add(side, getValue(items.Single(item => getSide(item) == wanted)));
        }

        return values;
    }

    /// <summary>Sends a message and waits for its answer.</summary>
    private async Task<TrainerMessage> ExchangeAsync(
        HostMessage message, TrainerMessage.MessageOneofCase expected, CancellationToken cancellationToken)
    {
        canEnd = false;
        cancellationToken.ThrowIfCancellationRequested();
        using var silence = new CancellationTokenSource(SilenceLimit, timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, silence.Token);
        try
        {
            var isSent = await TrySendAsync(message, either.Token);
            while (await call.ResponseStream.MoveNext(either.Token))
            {
                wasReached = true;
                var answer = call.ResponseStream.Current;
                if (answer.MessageCase == TrainerMessage.MessageOneofCase.Alive)
                {
                    silence.CancelAfter(SilenceLimit);
                }
                else if (answer.MessageCase == TrainerMessage.MessageOneofCase.Failure)
                {
                    throw new TrainerFailedException("it reported an error", answer.Failure.Text);
                }
                else if (!isSent || answer.MessageCase != expected)
                {
                    throw new TrainerFailedException($"it sent {answer.MessageCase}, but {expected} was expected");
                }
                else
                {
                    return answer;
                }
            }
        }
        catch (Exception exception) when (
            exception is RpcException or OperationCanceledException or HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw silence.IsCancellationRequested
                ? new TrainerFailedException(
                    $"it gave no sign of life for {SilenceLimit.TotalMinutes} minutes", innerException: exception)
                : ToFailure(exception);
        }

        throw new TrainerFailedException("it ended the call without an answer");
    }

    /// <summary>
    /// Returns false when the call is over. Its reason comes with the next read. gRPC gives the exceptions of the HTTP
    /// stream through as they are: <see cref="IOException"/> when the connection breaks during the write,
    /// <see cref="ObjectDisposedException"/> when the stream was already closed. An <see cref="HttpRequestException"/> is
    /// not caught: the server has refused the stream, and .NET repeats the request without this message, so that a read
    /// would wait for an answer that cannot come.
    /// </summary>
    private async Task<bool> TrySendAsync(HostMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await call.RequestStream.WriteAsync(message, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is RpcException or IOException or ObjectDisposedException)
        {
            // The connection can break in the same moment.
            cancellationToken.ThrowIfCancellationRequested();
            return false;
        }
    }

    private Exception ToFailure(Exception exception)
    {
        if (!wasReached && exception is HttpRequestException)
        {
            return new TrainerNotAvailableException("it cannot be reached", exception);
        }

        if (!wasReached && exception is RpcException { Status: var status })
        {
            if (status.StatusCode == StatusCode.ResourceExhausted)
            {
                return new TrainerNotAvailableException("it is busy with another training", exception);
            }

            // With an exception of its own the status comes from the client: there was no answer of a trainer.
            if (status.StatusCode == StatusCode.Unavailable || status.DebugException is not null)
            {
                return new TrainerNotAvailableException("it cannot be reached", exception);
            }
        }

        return new TrainerFailedException("the connection broke", innerException: exception);
    }

    /// <summary>Tells the trainer that the training is over and waits for its end of the call.</summary>
    private async Task EndAsync()
    {
        using var limit = new CancellationTokenSource(EndLimit, timeProvider);
        try
        {
            await call.RequestStream.CompleteAsync().WaitAsync(limit.Token);
            while (await call.ResponseStream.MoveNext(limit.Token))
            {
                // Signs of life.
            }
        }
        catch (Exception exception) when (
            exception is RpcException or OperationCanceledException or InvalidOperationException)
        {
            // The training is over and its model is here, so it does not matter how the call ends.
        }
    }
}
