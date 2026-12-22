# State: 0008-results

stage: done                 # spec | spec-review | preflight | plan | implement | test | review | done
status: complete
mode: interactive      # interactive | batch
branch: feature/0008-results
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
base commit: 04972d2f1f9a828d3227486c4f828d79e20be5a6
test round: 3          # max 6
review round: 2        # max 6
baseline: 414 passed in 3 projects, all green
updated: 2026-12-22

## Next step
- Done. Open: the line "event bus interfaces" in `CLAUDE.md` (RV-4) waits for the user. The decisions behind the spec:
  1. DECIDED 2026-12-21 (user): figures of a series: success rate; average, median, minimum and maximum of steps and turns of won episodes; share of blocked steps; comparison of series side by side; how many times longer than the shortest path the won episodes are (the shortest path of each map is a new number saved per episode); losses counted by reason (today only the turn limit; enemies come with a later feature).
  2. DECIDED 2026-12-21 (user): Statistics computes on request from the results saved by Simulation, through its contract; no copy of its own, no event bus in 0008 (it comes with the first feature that needs it). Reason: a copy can differ from the results after a crash. To change: ADR 0002, ADR 0003, overview, rules `statistics.md`, `simulation.md`, `host-api.md`. Measured 2026-12-21, throwaway postgres:18, 5 series of 1,000,000 synthetic results: all figures of one series 0.4 to 0.5 s, without medians 0.06 to 0.08 s, for 100,000 results 0.03 s.
  3. DECIDED 2026-12-21 (user): an optional filter given at the start of a series: outcome, steps from-to, length of the path compared with the shortest from-to; an episode is recorded when it matches all given conditions. By default nothing is recorded.
  4. DECIDED 2026-12-21 (user): a limit of recordings per series, given at the start with the filter: default 100, 1 to 1,000. The first matching episodes to finish are recorded, the others are only counted ("100 of 390,000 matching"). No special case for long episodes. Measured 2026-12-21, throwaway postgres:18, synthetic recordings in `jsonb`, stored size after compression (as text):

     | Grid, steps | Named fields per step | Short arrays per step |
     |---|---|---|
     | 10x10, 300 | 4.8 KB (35 KB) | 3.6 KB (8.5 KB) |
     | 10x10, 600 (the most with default settings) | 9.1 KB (69 KB) | 6.9 KB (17 KB) |
     | 100x100, 600 | 27 KB (164 KB) | 25 KB (53 KB) |
     | 100x100, 100,000 (the most possible) | 1.6 MB (12 MB) | 1.2 MB (3.2 MB) |

     For the spec: a batch of up to 1,000 results must not hold 1,000 of the longest recordings in memory.
  5. DECIDED 2026-12-21 (user): header in columns with a format version; body in `jsonb`: initial state and the steps with their changes, readable field names; an old version stays readable. Whoever changes the format keeps the reading of the earlier versions.
  6. Starting from any step of a recording. User (2026-12-21): initial state, apply the changes up to the step, run on from there; saw no choice to make. Taken by the Architect and told to the user, confirm with the draft: a series of N episodes on one map, N = 1 for a single episode; source: recording and step, or JSON of a state; the series keeps its own copy of the map. For the spec: recording needs an on/off switch apart from the conditions, so that a series of 1 can be recorded without a condition.
  7. DECIDED 2026-12-21 (user): only by the user: cancel of a series deletes its recordings too; a new command deletes only the recordings of a series and keeps its results; nothing automatic.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | test 1 | major | AC-19: a series without recording is about 5% to 7% slower than before the feature (limit 5%) | fixed (`reports/implement-4.md`) |
| RV-1 | review 1 | major | A list of damaged objects in `map` has no limit: 3 MB of `{}` need gigabytes of memory | fixed (`reports/implement-5.md`) |
| RV-2 | review 1 | minor | A body above 30 MB is answered with 500 instead of an error of the client | fixed (`reports/implement-5.md`) |
| RV-3 | review 1 | minor | A saved recording with an impossible state is not reported as unreadable | fixed (`reports/implement-5.md`) |
| RV-4 | review 1 | minor | Outdated sentences: two in the glossary, one in `CLAUDE.md` ("event bus interfaces") | glossary fixed; `CLAUDE.md` waits for the user |
| RV-5 | review 2 | minor | ADR 0003 does not name requests that the server refuses | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; discussion of seven decisions started
- 2026-12-21: seven decisions agreed with the user; measurements and trial build passed; draft written
- 2026-12-21: the user confirmed the four open proposals; draft handed to external review
- 2026-12-21: review round 1 decided: 11 accepted, 1 partly (`reports/spec-review.md`); spec updated
- 2026-12-21: spec approved by the user
- 2026-12-22: preflight passed, no FAIL. WARN, all expected: Compose database not created, ports not configured, no Playwright project
- 2026-12-22: plan written; four assumptions checked with a throwaway program (P1 to P4), all confirmed; waits for the user
- 2026-12-22: plan approved by the user; the block share stays `blockSharePercent` in the API
- 2026-12-22: T-9 (docs) done; T-1 and T-2 delegated to the implementer
- 2026-12-22: T-1 and T-2 done (`reports/implement-1.md`), 472 unit tests and 47 integration tests green; T-3 to T-5 delegated to the implementer
- 2026-12-22: T-3 to T-5 done (`reports/implement-2.md`), 525 unit tests and 47 integration tests green. Accepted by the Architect: a saved ready map that is not a valid state counts as unreadable; the query `GetRecording` reads through `RecordingFormat`, which returns a domain type (plan D-3). T-6 to T-8 delegated, with a value comparer for the bodies (a warning of EF Core at every start)
- 2026-12-22: T-6 to T-8 done (`reports/implement-3.md`), 621 unit tests and 48 integration tests green. Accepted by the Architect: the shape of the API as in the report; `ListSeriesDto` became `PageDto`, shared by both lists. Test round 1 started
- 2026-12-22: test round 1 (`reports/test-1.md`): 22 of 23 criteria pass, 721 tests green in the Architect's own run too; TD-1 (major, speed) back to the implementer. For information, no limit in the spec: 1.8 GB peak when 12 threads record episodes of 100,000 steps
- 2026-12-22: TD-1 fixed: big saves are prepared (`SaveBatchPreparation`); the implementer measured 15% to 24% faster than the base commit. Test round 2 started, with a test that guards the preparation
- 2026-12-22: test round 2 passed (`reports/test-2.md`): TD-1 confirmed fixed, 14% to 17% faster than the base commit; 655 unit and 81 integration tests green. Review round 1 started
- 2026-12-22: review round 1 (`reports/review-1.md`): one major, three minor findings, all accepted; RV-1 to RV-3 back to the implementer
- 2026-12-22: RV-1 to RV-3 fixed, 676 unit tests green in the Architect's own run; test round 3 started
- 2026-12-22: test round 3 passed (`reports/test-3.md`): RV-1 to RV-3 confirmed fixed, 676 unit and 84 integration tests green. Review round 2 started
- 2026-12-22: review round 2 approved (`reports/review-2.md`), RV-5 fixed in the ADR. Feature done on its branch, not merged, not pushed
- 2026-12-22: the user approved the merge into `main` and the push
