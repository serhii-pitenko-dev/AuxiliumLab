# Test 4: OC-4 and the full runs of AC-48 (Architect)

**Result: AC-49 passes. AC-48 fails: 2 of the 3 runs of *after* failed (TD-5).**

Two clones: *before* `e6fb12a`, *after* `a068dfe`, each built and warmed up with one class. Load of the processor in the minute before the first run: 6.3 %. Start 2026-12-31 19:18.

## Total
| Run | Version | Exit code | Seconds |
|---|---|---|---|
| 1 | before | 0 | 910 |
| 2 | after | 0 | 387 |
| 3 | after | 1 | 383 |
| 4 | before | 0 | 900 |
| 5 | before | 0 | 898 |
| 6 | after | 1 | 391 |

Median before 900 s, after 387 s: 43 % (AC-49 asks for at most 50 %). The heavy project alone sets the length of a run of *after* and passed all three times, so the failures do not make the total shorter. Runs 3 and 6 are failed runs all the same; the three runs after the fix give the times again.

## Per project (runs 1, 4, 5 and 2, 3, 6)
| Project | Before | After |
|---|---|---|
| IntegrationTests | 15:02, 14:56, 14:51 (253 tests) | 5:10, 4:46 failed, 5:06 failed (230 tests) |
| Heavy.IntegrationTests | - | 6:17, 6:17, 6:22 (23 tests) |
| Host.UnitTests | 2:04, 1:58, 1:58 | 2:14, 2:07, 2:09 |
| UI.Web.UnitTests | 1:04, 1:00, 0:59 | 1:09, 1:03, 1:06 |
| Simulation.UnitTests | 0:53, 0:53, 0:51 | 1:00, 0:56, 0:56 |
| the other three | below 0:07 each | below 0:07 each |

## TD-5 (major): the fixed port of a test server can be taken inside Docker
- Run 3: all 8 tests of `SeriesRestartTests`; run 6: all 9 of `RecordingViewingTests`. Both at the start of the class: `failed to bind host port 0.0.0.0:53100/tcp: address already in use` (60914 in run 6).
- `PostgresServer.GetFreePort` asks Windows for a free port, which comes from 49152 to 65535. Docker binds the port also inside its Linux machine, whose outgoing connections use 32768 to 60999. Windows does not see those.
- Verified: 60 open connections to a published port took 60 ports in the Linux machine; `docker run -p` with four of them, all free on Windows, failed with the same message; a port below 32768 started.
- `GetFreePort` is older than part T. Likely, not measured: it shows now because more test connections are open at the same time.
- Fix: choose the port below both ranges.
