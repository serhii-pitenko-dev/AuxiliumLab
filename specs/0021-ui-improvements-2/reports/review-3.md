# Review 3: changes since f880d68

**Verdict: approve.** No blocker, no major, 1 new minor finding (RV-4). Reviewed commit `d14bc42d8db19b44c85dee735a527c8ad71be017`, compared with `f880d687f4c17b5c477b66449dc85bebcbf20c46`, base `24bf1a29c5c641ec168029fb0345239010716a44`. Shortened by the Architect.

Only three test files and `specs/` changed since review 2. All mechanical checks passed. The reviewer ran no tests.

| Id | Status | Evidence |
|---|---|---|
| RV-2 | fixed | the whole list of the dialog is compared; a ticked row that disappears behind the open dialog still counts |
| RV-3 | fixed | all four stages calculated again: 200, 200, 400, 202 turns |
| TD-5 | fixed | 20000 to 31999 is below both ranges; excluded ports lead to the next try; no other socket error is swallowed; no retry of the container start |

Requirement 38 is kept: only preparation changed.

## RV-4, minor, `tests/Shared/Integration/PostgresServer.cs:191`: the check does not see every port that is taken
A bind to `IPAddress.Any` without `ExclusiveAddressUse` succeeds although another program listens on the port only on localhost or on `[::]`. Then the server of a test class would be unreachable. About 0.1 % per full run (three such programs in the range now).

Measured with sockets on .NET 11.0.1:

| Port taken by | `Any` | `Any`, exclusive | `TcpListener.Create`, exclusive |
|---|---|---|---|
| 0.0.0.0 | seen | seen | seen |
| 127.0.0.1 | not seen | seen | seen |
| `[::1]` | not seen | not seen | seen |
| `[::]`, both protocols | not seen | not seen | seen |

Fix: `TcpListener.Create(port)` with `ExclusiveAddressUse = true`.
