using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Integrations.AI.Training;

/// <summary>The client of the trainer (<c>contracts/trainer.proto</c>). Connects only when it is asked something.</summary>
internal sealed partial class GrpcTrainer : ITrainer, IDisposable
{
    private static readonly TimeSpan StatusLimit = TimeSpan.FromSeconds(2);

    private readonly GrpcChannel channel;
    private readonly Trainer.TrainerClient client;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<GrpcTrainer> logger;

    public GrpcTrainer(string address, TimeProvider timeProvider, ILogger<GrpcTrainer> logger)
        : this(
            address,
            timeProvider,
            logger,
            // The trainer is on this computer: never through a proxy, and a connection that takes longer will not come.
            new SocketsHttpHandler { UseProxy = false, ConnectTimeout = StatusLimit })
    {
    }

    /// <summary>For tests, with a handler that fails at a chosen moment. The handler is disposed with the trainer.</summary>
    internal GrpcTrainer(
        string address, TimeProvider timeProvider, ILogger<GrpcTrainer> logger, HttpMessageHandler handler)
    {
        this.timeProvider = timeProvider;
        this.logger = logger;
        channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
        {
            HttpHandler = handler,
            DisposeHttpClient = true,
        });
        client = new Trainer.TrainerClient(channel);
    }

    public async Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(StatusLimit, timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            var reply = await client.GetStatusAsync(new StatusRequest(), cancellationToken: either.Token);
            return new TrainerStatus(IsReachable: true, reply.Busy);
        }
        catch (Exception exception) when (exception is RpcException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogNotReachable(exception);
            return new TrainerStatus(IsReachable: false, IsBusy: false);
        }
    }

    public async Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken) =>
        await GrpcTrainerSession.OpenAsync(client, start, timeProvider, cancellationToken);

    public void Dispose() => channel.Dispose();

    [LoggerMessage(LogLevel.Debug, "The trainer cannot be reached")]
    private partial void LogNotReachable(Exception exception);
}
