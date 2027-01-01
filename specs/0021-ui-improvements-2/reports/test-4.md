# Test 4: OC-3, OC-4 and the full runs of AC-48 (Architect)

**Result: AC-48 and AC-49 pass after the fix of TD-5.** Before it 2 of the 3 runs of *after* failed.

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

## Again after the fix: `b375426` (all of 0021, with TD-5 and RV-4)
Load before the first run 4.1 %. Three runs in a row in the repository folder, no change in between, each with exit code 0 and all 3,757 tests:

| Run | Seconds | Heavy | Integration | Host | UI.Web | Simulation |
|---|---|---|---|---|---|---|
| 1 | 436 | 6:56 | 5:53 | 2:36 | 1:47 | 1:06 |
| 2 | 419 | 6:52 | 5:50 | 2:29 | 1:42 | 1:02 |
| 3 | 416 | 6:52 | 5:48 | 2:31 | 1:44 | 1:02 |

- **AC-48, three passes in a row: pass.** The plan names the runs of the commit right after part T for this. They failed, so the final commit of the feature took their place.
- **AC-49: pass.** Median 419 s against 900 s before: 47 %, although the final commit has 415 more tests than the version before had. The commit right after part T had 387 s, 43 %.

## AC-48, the other parts
- **Each integration project alone after a clean build:** new clone, only this project built and run, both clones at the same time. Integration 264 of 264 in 5:18, heavy 24 of 24 in 6:18, both exit code 0.
- **Never two Hosts in one process:** the heavy project is `DoNotParallelize` as a whole; in the other one every class with a Host has the attribute (searched).
- **Refusals of the broken copies:** passed in `test-1a.md` (OC-3).

`full-tests.ps1 affected` runs the projects one after another, so both complete need about 12 minutes (number in `.claude/agents/implementer.md`).
