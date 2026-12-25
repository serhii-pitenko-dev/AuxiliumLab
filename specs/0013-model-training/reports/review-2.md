# Review round 2: 0013-model-training

- Reviewed commit: `3246ad344ad0315c1c868f4623538bcd58ae0a2f`, the changes since `04665c2d1e1324e6d827eb5e4c478546556fa096` and what they affect; for the rest `review-1.md` counts.
- **Verdict: approve.** No blocker, no major, no new finding. **TD-2 confirmed as fixed.** TD-3 stays minor with a corrected description.

(Saved by the Architect from the reviewer's report, shortened.)

## TD-2
Read against the source of Grpc.Net.Client 2.85.0 and .NET 11.0.1; `GrpcTrainerTests` run in a clone: 31 of 31 green now, 9 of 31 red with the old `GrpcTrainerSession.cs`.

| Place | Exceptions of a broken connection | Ends as |
|---|---|---|
| Write | `RpcException`, `IOException`, `ObjectDisposedException` | the next read gives the reason: *not available* before the first answer, *failed* after it |
| Write, stream refused | `HttpRequestException` | the same, at once, without a read |
| `MoveNext`, `GetStatusAsync` | `RpcException` only | as before |
| `EndAsync`, `DisposeAsync` | `RpcException` only, swallowed | nothing is thrown |

- `InvalidOperationException` at a write: in this version only after `CompleteAsync` or during another write, and the session does neither. Internal behavior of the library: check again when its version changes.
- Only by source: headers that cannot be decoded give a raw `HPackDecodingException`. That needs a server that violates HTTP/2, so it is no finding.
- Cancel first, then silence, then the reason of the connection, as before.
- `TrainingRun`: a refused first write now also waits up to a minute for the trainer. No defect.
- The new tests force the order that they claim.

## TD-3, new evidence, stays minor
- `GrpcTrainerSession.cs:138-143` with `ml/trainer/service.py` (`Train`); requirement 12, ADR 0006.
- When a server refuses the stream after the first message was written, .NET repeats the request without the message. The trainer sends its signs of life before it has read `StartTraining`, and each one extends the silence limit: neither side gives up. In an experiment with a small HTTP/2 server `OpenAsync` still waited after 60 minutes (controlled clock); without signs of life it ended after 2 minutes.
- Consequence: the training stays `Running` with 0 episodes and holds the queue until the user cancels it. The cancel works, no data is lost.
- Minor, because no real trigger is known: the refusing trainer must accept the repeated request at once, and one that shuts down closes its port.
- Proposed fix: do not extend the silence limit on `Alive` while `Started` is expected.

## Earlier findings
TD-1, TD-3 and RV-1 to RV-6: not fixed, known.

## Mandatory checks
`check-references.ps1` exit 0; no forbidden randomness or time; `Domain/` clean; `Add<Context>` only in Host, Migrations and tests; Host uses no type of the UI; error codes ok; gRPC, Protobuf and ONNX only in Integrations.AI; ADR 0004 unchanged (RV-2 stays); names and scope ok.

## Not checked
Integration project, Host, Docker and the real trainer (relies on `test-2.md`); the full unit run; AC-26 is pending.
