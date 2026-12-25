using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using Aisandbox.Training.V1;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>
/// The HTTP connection of the client, without a network. The first messages get the given answers, one each; the write of
/// the next one fails with the exception of <paramref name="failWrite"/>, and only after that the request itself fails.
/// Over a real connection this order depends on luck.
/// </summary>
internal sealed class BreakingHandler(Action failWrite, params TrainerMessage[] answers) : HttpMessageHandler
{
    private readonly TaskCompletionSource broken = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Pipe response = new();

    private Action FailWrite { get; } = failWrite;

    private TrainerMessage[] Answers { get; } = answers;

    /// <summary>False: the request goes on after the failed write, until it is cancelled.</summary>
    public bool GivesReason { get; init; } = true;

    /// <summary>Completes when a write has failed.</summary>
    public Task Broken => broken.Task;

    /// <summary>The connection breaks now, not at a write.</summary>
    public void Break()
    {
        broken.TrySetResult();
        response.Writer.Complete(CreateReason());
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Runs until the client closes its side, as in SocketsHttpHandler.
        var sending = request.Content!.CopyToAsync(new RequestStream(this), cancellationToken);
        if (Answers.Length > 0)
        {
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                RequestMessage = request,
                Content = new StreamContent(response.Reader.AsStream())
                {
                    Headers = { ContentType = new MediaTypeHeaderValue("application/grpc") },
                },
            };
        }

        await Task.WhenAny(sending, Broken).WaitAsync(cancellationToken);
        if (!GivesReason)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        throw new HttpRequestException("The connection broke.", CreateReason());
    }

    private static IOException CreateReason() => new("The connection was aborted.");

    private sealed class RequestStream(BreakingHandler handler) : Stream
    {
        private int messages;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>gRPC writes every message with one call.</summary>
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (messages < handler.Answers.Length)
            {
                await handler.response.Writer.WriteAsync(GrpcFrames.ToFrame(handler.Answers[messages++]), cancellationToken);
                return;
            }

            try
            {
                handler.FailWrite();
            }
            finally
            {
                handler.Break();
            }
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
