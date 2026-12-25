# State: 0013-model-training

stage: done       # spec | spec-review | preflight | plan | implement | test | review | done
status: complete    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive            # interactive | batch
branch: feature/0013-model-training
from: batch/2026-12-24-1139
reviewed commit: 3246ad344ad0315c1c868f4623538bcd58ae0a2f # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 08aa81a39396bef034ee4d458b55f68fed7f8dfc
test round: 2          # max 6
review round: 2        # max 6
baseline: 1864 passed, all green (5 unit test projects)
updated: 2026-12-25

## Next step
- None.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | test 1 | minor | The page of a training says *Completed early* also when the last two stages are below the threshold and no stage is left (`TrainingTexts.GetSummary`) | minor-left |
| TD-2 | all tests of the batch | major | A connection that breaks while a message is written throws a plain `IOException`, which `GrpcTrainerSession.TrySendAsync` does not catch: the training ends as *engine failed* instead of *trainer not available* or *trainer failed* (AC-12), found by `ConnectionThatClosesAtOnceIsNotAvailable` | fixed |
| TD-3 | implement 6, review 2 | minor | A server refuses the stream after the first message was written: .NET repeats the request without it, the signs of life extend the silence limit, and the training stays `Running` with 0 episodes until the user cancels it. Shown with a test server; no trigger with the real trainer is known. Fix: do not extend the limit while `Started` is expected | minor-left |
| RV-1 | review 1 | minor | ADR 0003: an empty line breaks the table of open decisions | minor-left |
| RV-2 | review 1 | minor | `SavePreset` returns the name of the model (ADR 0004) | minor-left |
| RV-3 | review 1 | minor | A model file that loads but fails when it is run gets a general error code instead of `ModelUnreadable` (not proven) | minor-left |
| RV-4 | review 1 | minor | After a deletion whose answer was lost, *Save* of a live run stays enabled until its 409 | minor-left |
| RV-5 | review 1 | minor | `TrainingStage.IsFinished` is not used | minor-left |
| RV-6 | review 1 | minor | `InMemorySeriesStore.cs` has Windows line ends in Git | minor-left |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-26 | `docker compose up -d --wait`, start Host, menu *Training*, *New training*, *Start*, watch the page: it is obvious which map the model is learning on, how far it is and how well it does | confirmed 2026-12-25 |

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-24: discussed with the user one question at a time, trial build and trial training passed, draft written; the user agreed to the visited cells in the input
- 2026-12-24: the user read the full text and asked for the external review
- 2026-12-24: external review, 15 findings: 11 accepted, 4 accepted partly, none rejected; the spec is changed, details in `reports/spec-review.md`
- 2026-12-24: approved by the user; the trial program and its image are deleted
- 2026-12-24: batch run; preflight OK (WARN: no ports, no Playwright project); F1 and F2 confirmed by experiments; plan written
- 2026-12-24: round A done (`reports/implement-1.md`): contract, trainer and container, 19 Python tests green
- 2026-12-24: round B done (`reports/implement-2.md`): input, playing with a model, gRPC client, ONNX; 1,932 unit tests green; plan: D-19 added (last input of an episode)
- 2026-12-24: round C (T-4, T-5) interrupted by the usage limit and a shutdown of the computer; its files are in the working copy, the rename of D-9 is green; the same implementer goes on
- 2026-12-24: round C done (`reports/implement-3.md`): domain, migration `Training`, one queue, run of a training; 2,019 unit tests green (checked by the Architect), 136 integration tests green (run by the implementer). Unexplained: `SeriesRestartTests` failed once at the start of the class (all 6 at 0 ms), then passed five times; the test round watches for it. The migration is not applied to the Compose database yet
- 2026-12-24: round D done (`reports/implement-4.md`): models in series, live runs and presets, API; 2,090 unit tests green (checked by the Architect), 142 integration tests green (output of the implementer's run read). New error code `ModelDeleted` (409)
- 2026-12-24: round E done (`reports/implement-5.md`): UI, ADR 0006, docs, rules; 2,166 unit tests green (checked by the Architect). Implementation complete, test round 1 started
- 2026-12-25: test round 1 (`reports/test-1.md`): every `test` criterion passes, 2,190 unit and 156 integration tests green, OC-1, OC-2, OC-3 pass, TD-1 minor. The tester shortens the long new integration tests before the measurements
- 2026-12-25: the long new integration tests shortened, all 156 green in 10 min 26 s (before 19 min)
- 2026-12-25: measurements OC-4, OC-5 not started: the user is using the computer (load 31.7% in one minute, limit 10%). They have no limit to pass, so the review goes first; done only after both. OC-4 runs on 10x10 with 10,000 turns and speed 2: the validator demands every map size up to the largest, and the largest rollout depends only on steps, games and radius
- 2026-12-25: review round 1 (`reports/review-1.md`): approve, RV-1 to RV-6 minor
- 2026-12-25: OC-4 reported (8.5 s, 810 MiB), OC-5 pass (11 min 4 s, all stages reached); test round 1 and review round 1 complete: done, AC-26 pending
- 2026-12-25: the run of all tests on the batch branch failed (`specs/runs/2026-12-24-1139.md`): TD-2. The user decided to fix it now (interactive); back to implement
- 2026-12-25: TD-2 fixed (`reports/implement-6.md`), 2,203 unit tests green (checked by the Architect); test round 2: OC-3 is repeated, because the fix changes how a lost trainer is handled
- 2026-12-25: test round 2 (`reports/test-2.md`): TD-2 confirmed as fixed, no new defects, 2,203 unit and 157 integration tests green, OC-3 repeated and passed
- 2026-12-25: review round 2 (`reports/review-2.md`): approve, TD-2 confirmed, TD-3 described anew; done, AC-26 pending
- 2026-12-25: the user tried the application and accepted the run: AC-26 confirmed, complete
