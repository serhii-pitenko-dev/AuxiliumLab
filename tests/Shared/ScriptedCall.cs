using System.Buffers.Binary;
using Aisandbox.Training.V1;
using Google.Protobuf;
using Microsoft.AspNetCore.Http;

namespace AiSandBox.Tests.Shared;

internal enum ScriptedCallEnd
{
    /// <summary>Host closed its side of the stream: the training was over.</summary>
    ClosedByHost = 1,

    /// <summary>Host cancelled the call, or its connection broke.</summary>
    Cancelled = 2,

    /// <summary>The script returned before Host had closed its side.</summary>
    EndedByScript = 3,
}

/// <summary>
/// One training from the side of the <see cref="ScriptedTrainer"/>. Its methods are used one at a time: by the script, or by
/// the test while the script is silent. When the call is over they throw <see cref="OperationCanceledException"/>, which the
/// script lets through.
/// </summary>
internal sealed class ScriptedCall
{
    private readonly HttpContext context;
    private readonly Action breakConnection;
    private readonly TaskCompletionSource<ScriptedCallEnd> ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<Side, int> sentLearnings = [];
    private bool closedByHost;

    public ScriptedCall(HttpContext context, Action breakConnection)
    {
        this.context = context;
        this.breakConnection = breakConnection;
        CancellationToken = context.RequestAborted;
        CancellationToken.Register(SetCancelled);
    }

    /// <summary>Completes when the call is over, also when the script does not read. Faulted when the script threw.</summary>
    public Task<ScriptedCallEnd> Ended => ended.Task;

    /// <summary>Cancelled when Host cancels the call or the connection breaks.</summary>
    public CancellationToken CancellationToken { get; }

    public bool IsOver => CancellationToken.IsCancellationRequested;

    /// <summary>
    /// How often each side has learned, a part of every answer. <see cref="PlayAsync"/> sets the sides and counts one
    /// learning of each at the end of every stage; the script can change the numbers.
    /// </summary>
    public Dictionary<Side, int> Learnings { get; } = new() { [Side.Hero] = 0 };

    /// <summary>What an answer says of a side that has learned, that is when its number has changed since the last answer.</summary>
    public Func<Side, Learned> GetLearned { get; set; } =
        _ => new Learned { Decisions = 256, Randomness = 0.5, Prediction = 0.25 };

    /// <summary>False: the script itself counts the learnings, also those at the end of a stage.</summary>
    public bool CountsLearnings { get; set; } = true;

    /// <summary>The model of each side at the end of a stage. Null: all get that of <see cref="PlayAsync"/>.</summary>
    public Func<Side, byte[]>? GetModel { get; set; }

    /// <summary>
    /// The usual course of a training: answers every message until Host closes its side. Checks nothing.
    /// </summary>
    /// <param name="model">Of every side that learns, the answer to the last step of every stage.</param>
    /// <param name="chooseAction">
    /// From the number of the message in the stage and the game of the actor that decides, both from 0, to the number of the
    /// action, 1 to 9.
    /// </param>
    /// <param name="insteadOf">
    /// Called with every message before it is answered. Returns true when the script is over: it has sent a failure, broken
    /// the connection and so on. It can also only wait, or look at the message, and return false.
    /// </param>
    public async Task PlayAsync(
        byte[] model, Func<int, int, int> chooseAction, Func<HostMessage, Task<bool>>? insteadOf = null)
    {
        var number = 0;
        while (await ReadAsync() is { } message)
        {
            if (insteadOf is not null && await insteadOf(message))
            {
                return;
            }

            if (message.StartTraining is { } start)
            {
                Learnings.Clear();
                sentLearnings.Clear();
                foreach (var side in start.Sides)
                {
                    Learnings[side.Side] = 0;
                }

                await SendStartedAsync();
                continue;
            }

            if (message.Step is { FinishStage: true })
            {
                foreach (var side in CountsLearnings ? Learnings.Keys.ToList() : [])
                {
                    Learnings[side]++;
                }

                await SendModelAsync(model);
                continue;
            }

            number = message.StartStage is null ? number + 1 : 0;
            var deciders = message.StartStage?.Deciders ?? message.Step.Deciders;
            await SendActionsAsync([.. deciders.Select(actor => chooseAction(number, actor.Game))]);
        }
    }

    /// <summary>Returns null when Host has closed its side.</summary>
    public async Task<HostMessage?> ReadAsync()
    {
        var message = await UseAsync(() => GrpcFrames.ReadAsync(context, HostMessage.Parser));
        closedByHost |= message is null;
        return message;
    }

    public Task SendStartedAsync() => SendAsync(new TrainerMessage
    {
        Started = new Started
        {
            LearningParameters = { ["batch_size"] = "256" },
            Versions = { ["python"] = "3.13" },
        },
    });

    public Task SendActionsAsync(params int[] actions) =>
        SendAsync(new TrainerMessage { Actions = new Actions { Actions_ = { actions }, Learnings = { GetLearnings() } } });

    /// <summary>The model of every side that learns, unless <see cref="GetModel"/> has one for each.</summary>
    public Task SendModelAsync(byte[] onnx) => SendAsync(new TrainerMessage
    {
        StageModels = new StageModels
        {
            Models = { Learnings.Keys.Select(side => new SideModel { Side = side, Onnx = ByteString.CopyFrom(GetModel?.Invoke(side) ?? onnx) }) },
            Learnings = { GetLearnings() },
        },
    });

    /// <summary>The script should return after it, as the real trainer ends the call.</summary>
    public Task SendFailureAsync(string text) =>
        SendAsync(new TrainerMessage { Failure = new Failure { Text = text } });

    public Task SendAliveAsync() => SendAsync(new TrainerMessage { Alive = new Alive() });

    public async Task SendAsync(TrainerMessage message) => await UseAsync(async () =>
    {
        await GrpcFrames.WriteAsync(context, message);
        return true;
    });

    /// <summary>Sends nothing any more until the call is over; then it throws.</summary>
    public Task StaySilentAsync() => Task.Delay(Timeout.Infinite, CancellationToken);

    /// <summary>The connection is gone without an end of the call. Throws.</summary>
    public async Task BreakConnectionAsync()
    {
        breakConnection();
        await StaySilentAsync();
    }

    /// <summary>
    /// The connection breaks while Host is still writing its next message. That is certain only when the message is larger
    /// than what Kestrel takes without a reader (about 1 MB). Throws.
    /// </summary>
    public async Task BreakConnectionInMessageAsync()
    {
        await UseAsync(async () => await context.Request.Body.ReadAsync(new byte[1], CancellationToken));
        await BreakConnectionAsync();
    }

    /// <summary>
    /// Waits until Host cannot go on writing, because it has sent all that it can without a reader. Only for a script that
    /// has read nothing and has sent enough answers in advance.
    /// </summary>
    public async Task WaitForFullWindowAsync()
    {
        while (true)
        {
            if (context.Request.BodyReader.TryRead(out var result))
            {
                // Nothing counts as read, so Host gets no room for more.
                var length = result.Buffer.Length;
                context.Request.BodyReader.AdvanceTo(result.Buffer.Start);
                if (length >= ScriptedTrainer.WindowSize)
                {
                    return;
                }
            }

            await Task.Delay(10, CancellationToken);
        }
    }

    internal void SetCancelled() => ended.TrySetResult(ScriptedCallEnd.Cancelled);

    internal void SetEnded() =>
        ended.TrySetResult(closedByHost ? ScriptedCallEnd.ClosedByHost : ScriptedCallEnd.EndedByScript);

    internal void SetFaulted(Exception exception) => ended.TrySetException(exception);

    private List<Learnings> GetLearnings()
    {
        var items = new List<Learnings>();
        foreach (var (side, count) in Learnings)
        {
            var hasLearned = count != sentLearnings.GetValueOrDefault(side);
            items.Add(new Learnings { Side = side, Count = count, Learned = hasLearned ? GetLearned(side) : null });
            sentLearnings[side] = count;
        }

        return items;
    }

    /// <summary>Kestrel has several exceptions for a call that is over.</summary>
    private async Task<T> UseAsync<T>(Func<Task<T>> use)
    {
        try
        {
            return await use();
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            // The token can come a moment later than the exception.
            await StaySilentAsync();
            throw;
        }
    }
}

/// <summary>A message of gRPC in HTTP/2: a flag for the compression, 4 bytes with the length, the message.</summary>
internal static class GrpcFrames
{
    private const int HeaderLength = 5;

    /// <summary>Returns null at the end of the stream.</summary>
    public static async Task<T?> ReadAsync<T>(HttpContext context, MessageParser<T> parser)
        where T : class, IMessage<T>
    {
        var header = new byte[HeaderLength];
        var read = await context.Request.Body.ReadAtLeastAsync(
            header, HeaderLength, throwOnEndOfStream: false, context.RequestAborted);
        if (read == 0)
        {
            return null;
        }

        if (read < HeaderLength || header[0] != 0)
        {
            throw new InvalidDataException("The client sent no uncompressed message.");
        }

        var message = new byte[BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1))];
        await context.Request.Body.ReadExactlyAsync(message, context.RequestAborted);
        return parser.ParseFrom(message);
    }

    public static async Task WriteAsync(HttpContext context, IMessage message)
    {
        await context.Response.Body.WriteAsync(ToFrame(message), context.RequestAborted);
        await context.Response.Body.FlushAsync(context.RequestAborted);
    }

    public static byte[] ToFrame(IMessage message)
    {
        var frame = new byte[HeaderLength + message.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1), frame.Length - HeaderLength);
        message.WriteTo(frame.AsSpan(HeaderLength));
        return frame;
    }
}
