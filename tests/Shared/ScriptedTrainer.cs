using System.Collections.Concurrent;
using System.Net;
using System.Threading.Channels;
using Aisandbox.Training.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AiSandBox.Tests.Shared;

/// <summary>
/// A gRPC server that speaks <c>contracts/trainer.proto</c>, without Python and the container. A script answers every
/// training (<see cref="ScriptedCall"/>). The protocol is written by hand on Kestrel, because a package for a gRPC server
/// would be needed only here. Like the real trainer it takes one training at a time and is free before the call has ended.
/// </summary>
/// <example>
/// <code>
/// await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(model, (step, game) => 4));
/// // give trainer.Address to the client
/// var training = await trainer.WaitForCallAsync(cancellationToken);
/// var end = await training.Ended;
/// </code>
/// </example>
internal sealed class ScriptedTrainer : IAsyncDisposable
{
    private const string Service = "/aisandbox.training.v1.Trainer/";
    private const int Ok = 0;
    private const int ResourceExhausted = 8;
    private const int Internal = 13;

    /// <summary>How much of a call Host can send before the script reads it. The default of Kestrel, set to be known.</summary>
    internal const int WindowSize = 768 * 1024;

    private readonly ConcurrentDictionary<ConnectionContext, bool> connections = new();
    private readonly Channel<ScriptedCall> calls = Channel.CreateUnbounded<ScriptedCall>();
    private readonly Func<ScriptedCall, Task> script;
    private readonly WebApplication app;
    private int trainings;
    private volatile bool isBusy;
    private volatile bool answersStatus = true;

    private ScriptedTrainer(Func<ScriptedCall, Task> script, int port)
    {
        this.script = script;
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(1));
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            // A training can be silent for long and can send a lot.
            kestrel.Limits.MinRequestBodyDataRate = null;
            kestrel.Limits.MinResponseDataRate = null;
            kestrel.Limits.MaxRequestBodySize = null;
            kestrel.Limits.Http2.InitialStreamWindowSize = WindowSize;
            kestrel.Listen(IPAddress.Loopback, port, listen =>
            {
                listen.Protocols = HttpProtocols.Http2;
                listen.Use(next => async connection =>
                {
                    connections[connection] = true;
                    try
                    {
                        await next(connection);
                    }
                    finally
                    {
                        connections.TryRemove(connection, out _);
                    }
                });
            });
        });
        app = builder.Build();
        app.Run(HandleAsync);
    }

    /// <summary>For the setting <c>Trainer:Address</c>.</summary>
    public string Address { get; private set; } = "";

    /// <summary>To start another one later at the same address, as a container that was stopped and started again.</summary>
    public int Port => new Uri(Address).Port;

    /// <summary>True: a new training is refused, as if another one were still running. Also true while a script runs.</summary>
    public bool IsBusy
    {
        get => isBusy || Volatile.Read(ref trainings) > 0;
        set => isBusy = value;
    }

    /// <summary>False: a question for the status gets no answer.</summary>
    public bool AnswersStatus
    {
        get => answersStatus;
        set => answersStatus = value;
    }

    /// <param name="script">Runs for every training that is not refused. The call ends when it returns.</param>
    /// <param name="port">0: any free one.</param>
    public static async Task<ScriptedTrainer> StartAsync(Func<ScriptedCall, Task> script, int port = 0)
    {
        var trainer = new ScriptedTrainer(script, port);
        await trainer.app.StartAsync();
        trainer.Address = trainer.app.Urls.Single();
        return trainer;
    }

    /// <summary>Waits for the next training that is not refused. Every training is returned once, in their order.</summary>
    public async Task<ScriptedCall> WaitForCallAsync(CancellationToken cancellationToken) =>
        await calls.Reader.ReadAsync(cancellationToken);

    /// <summary>Closes all connections at once, without an end of the calls.</summary>
    public void BreakConnections()
    {
        foreach (var connection in connections.Keys)
        {
            connection.Abort();
        }
    }

    /// <summary>The trainer is off: its connections break and nobody listens at its address.</summary>
    public async ValueTask DisposeAsync()
    {
        BreakConnections();
        await app.StopAsync();
        await app.DisposeAsync();
    }

    private async Task HandleAsync(HttpContext context)
    {
        context.Response.ContentType = "application/grpc";
        if (context.Request.Path == Service + "GetStatus")
        {
            await AnswerStatusAsync(context);
        }
        else if (context.Request.Path == Service + "Train")
        {
            await TrainAsync(context);
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }
    }

    private async Task AnswerStatusAsync(HttpContext context)
    {
        if (!AnswersStatus)
        {
            await Task.Delay(Timeout.Infinite, context.RequestAborted).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return;
        }

        await GrpcFrames.ReadAsync(context, StatusRequest.Parser);
        await GrpcFrames.WriteAsync(context, new StatusReply { Busy = IsBusy });
        End(context, Ok);
    }

    private async Task TrainAsync(HttpContext context)
    {
        if (isBusy || Interlocked.CompareExchange(ref trainings, 1, 0) != 0)
        {
            End(context, ResourceExhausted, "The trainer is busy with another training.");
            return;
        }

        var call = new ScriptedCall(context, BreakConnections);
        calls.Writer.TryWrite(call);
        var status = Ok;
        var message = "";
        try
        {
            await context.Response.StartAsync(context.RequestAborted);
            await script(call);
        }
        catch (OperationCanceledException) when (call.IsOver)
        {
            call.SetCancelled();
            return;
        }
        catch (Exception exception)
        {
            // A fault of the script. The test sees it in ScriptedCall.Ended.
            call.SetFaulted(exception);
            (status, message) = (Internal, "The script has failed.");
        }
        finally
        {
            Volatile.Write(ref trainings, 0);
        }

        End(context, status, message);
        call.SetEnded();
    }

    private static void End(HttpContext context, int status, string message = "")
    {
        context.Response.AppendTrailer("grpc-status", $"{status}");
        if (message.Length > 0)
        {
            context.Response.AppendTrailer("grpc-message", Uri.EscapeDataString(message));
        }
    }
}
