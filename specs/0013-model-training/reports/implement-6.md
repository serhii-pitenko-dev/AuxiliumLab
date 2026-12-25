# Implementation round 6: TD-2

Result: TD-2 fixed. Nothing is committed. No new package, no change of a public contract. `state.md` is not changed.

| Check | Result |
|---|---|
| Build of the solution, `--no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | exit code 0 |
| Unit tests | 2,203 green (Decision 40, Host 385, Integrations.AI 44, Simulation 1,218, Statistics 15, UI.Web 501), 13 of them new |
| Integration tests | not run, as asked; their project builds (it shares `ScriptedCall.cs`) |

## Cause
Versions: Grpc.Net.Client 2.85.0, .NET 11.0.1. "Source" is the source at exactly these tags.

| Place | What it can throw when the connection breaks | Basis |
|---|---|---|
| `WriteAsync` | `RpcException` when the call is already over or cancelled. Otherwise the exception of the HTTP stream as it is: `WriteMessageAsync` replaces only `OperationCanceledException` and `ObjectDisposedException`, and only when the call has already ended | source [1], [2]; `IOException` seen in the trace of TD-2 and in a new test over real HTTP/2 |
| - connection aborted | `IOException` | source [5], [6]; test |
| - stream refused, or GOAWAY for a stream not processed yet | `HttpRequestException` | source [5]; experiment |
| - stream already closed | `ObjectDisposedException` | source [5], [6] |
| `MoveNext` | only `RpcException` (`ResolveException` converts the rest). `ObjectDisposedException` or `InvalidOperationException` only for wrong use | source [3], [4] |
| `CompleteAsync` | nothing of the connection: it only sets a flag. `InvalidOperationException` or `ObjectDisposedException` only for wrong use | source [1] |
| Opening the call (`client.Train`) | nothing of the connection: the request runs in the background, its error comes with the read | source [4] |
| `GetStatusAsync` (one question, one answer) | only `RpcException` | source [4]; test |

The Microsoft page on the .NET client [7] does not describe the exceptions of a failed write. No issue of grpc-dotnet was found that describes exactly this case; the search was short.

**Second gap, found on the way.** After a refused stream .NET repeats the request by itself, but gRPC does not send the message again. Experiment outside the repository (a small server that answers the first data with GOAWAY): the write threw `HttpRequestException`, a second connection got the headers and no message, and the read had no answer after 8 seconds. Here the next read does **not** give the reason; Host would have waited for the silence limit.

**Third gap.** An `InvalidOperationException` or an `IOException` at the same moment as a cancel or the silence limit left the session raw.

## Fix
`GrpcTrainerSession`
- `TrySendAsync` catches `RpcException`, `IOException` and `ObjectDisposedException`, then the next read gives the reason. When the caller has cancelled or the silence limit is over, this decides the result.
- `HttpRequestException` is not followed by a read. It ends the exchange at once: *not available* before the trainer was reached, *trainer failed* after it.
- `InvalidOperationException` is no longer caught at the write (only its subclass `ObjectDisposedException`): gRPC uses it only for wrong use of the stream, so it would hide an error of our own.
- `EndAsync` is not changed: by the source no other exception of the connection can get there. A test breaks the connection after the last model.

`GrpcTrainer`
- `GetStatusAsync` is not changed, for the same reason; there is a test.
- Seam: an internal constructor that takes the `HttpMessageHandler`. The one that the product uses passes the same `SocketsHttpHandler` as before.

After a failed write with `IOException` the read gives `Unavailable`: `GrpcCall` sets the status of the failed request before it cancels its reader [4]. The tests check the result before and after the trainer was reached.

## Tests
- `BreakingHandler` (new): an HTTP handler without a network. The write fails first, the request only after it, so the order is fixed.
- `ScriptedCall.BreakConnectionInMessageAsync` (new): over real HTTP/2 the connection breaks after the first byte of a message of 8 MB, more than Kestrel takes without a reader, so the write is certainly still running.

With `GrpcTrainerSession.cs` of the last commit and the new tests, 9 of 31 failed:

| Test | Without the fix |
|---|---|
| `ConnectionThatBreaksInTheFirstMessageIsNotAvailable` (`IOException`, `HttpRequestException`) | the raw exception |
| `ConnectionThatBreaksInALaterMessageIsAFailure` (`IOException`, `HttpRequestException`) | the raw exception |
| `ConnectionThatBreaksInALargeMessageIsAFailure` (real HTTP/2) | `IOException`: *The request was aborted*, as in TD-2 |
| `CancelTogetherWithABrokenConnectionIsACancel` (cancel in the write, cancel after it) | `IOException` |
| `SilenceTogetherWithABrokenConnectionIsAFailure` | `IOException` |
| `ErrorThatIsNotOfTheConnectionStaysVisible` | hidden as *not available* |

Four new cases also pass without the fix and only guard what was right: `ObjectDisposedException` in the first and in a later message, `ConnectionThatBreaksInTheQuestionForTheStatusIsNotReachable`, `DisposingDoesNotThrowWhenTheConnectionIsBroken`.

## Repeats
- `GrpcTrainerTests` 80 times, 8 processes at the same time: 80 of 80 green, 31 tests each.
- The tests `ConnectionThat...`, with the one that found TD-2, 300 more times, 12 processes at the same time: all green.
- How often the old code fails under this load was not measured, so the proof of the fix is the tests with the fixed order, not the repeats.

## Left open
- When the trainer refuses the stream **after** the first message was written successfully, .NET also repeats the request without the message, and no write fails. By the source, the training then ends after 2 minutes as *trainer failed* (no sign of life) and not at once as *not available*. It needs a GOAWAY or a refused stream between the first message and the first answer, for example a trainer that is shut down at that moment. Not a failed write, so not changed here; not tried with the real trainer. The Architect decides whether it becomes a finding.

## Files
`src/AiSandBox.Integrations.AI/Training/GrpcTrainerSession.cs`, `GrpcTrainer.cs`; `tests/AiSandBox.Integrations.AI.UnitTests/GrpcTrainerTests.cs`, `BreakingHandler.cs` (new); `tests/Shared/ScriptedCall.cs`.

## Sources
1. https://github.com/grpc/grpc-dotnet/blob/v2.85.0/src/Grpc.Net.Client/Internal/HttpContentClientStreamWriter.cs
2. https://github.com/grpc/grpc-dotnet/blob/v2.85.0/src/Grpc.Net.Client/Internal/StreamExtensions.cs (`WriteMessageAsync`, `TryCreateCallCompleteException`)
3. https://github.com/grpc/grpc-dotnet/blob/v2.85.0/src/Grpc.Net.Client/Internal/HttpContentClientStreamReader.cs
4. https://github.com/grpc/grpc-dotnet/blob/v2.85.0/src/Grpc.Net.Client/Internal/GrpcCall.cs (`RunCall`, `ResolveException`, `CancelCall`); the message is given to the first stream only: `Internal/Http/PushStreamContent.cs`
5. https://github.com/dotnet/runtime/blob/v11.0.1/src/libraries/System.Net.Http/src/System/Net/Http/SocketsHttpHandler/Http2Stream.cs (`SendDataAsync`, `OnReset`); the repeat: `ConnectionPool/HttpConnectionPool.cs`
6. https://github.com/dotnet/runtime/blob/v11.0.1/src/libraries/System.Net.Http/src/System/Net/Http/SocketsHttpHandler/Http2Connection.cs (`PerformWriteAsync`, `SendAsync`)
7. https://learn.microsoft.com/en-us/aspnet/core/grpc/client
