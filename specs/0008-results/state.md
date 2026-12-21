# State: 0008-results

stage: spec            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user
mode: interactive      # interactive | batch
branch:                # feature/NNNN-short-name, from main plus merged dependency branches
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-21

## Next step
- Discuss with the user, one at a time:
  1. DECIDED 2026-12-21 (user): figures of a series: success rate; average, median, minimum and maximum of steps and turns of won episodes; share of blocked steps; comparison of series side by side; how many times longer than the shortest path the won episodes are (the shortest path of each map is a new number saved per episode); losses counted by reason (today only the turn limit; enemies come with a later feature).
  2. DECIDED 2026-12-21 (user): Statistics computes on request from the results saved by Simulation, through its contract; no copy of its own, no event bus in 0008 (it comes with the first feature that needs it). Reason: a copy can differ from the results after a crash. To change: ADR 0002, ADR 0003, overview, rules `statistics.md`, `simulation.md`, `host-api.md`. Measured 2026-12-21, throwaway postgres:18, 5 series of 1,000,000 synthetic results: all figures of one series 0.4 to 0.5 s, without medians 0.06 to 0.08 s, for 100,000 results 0.03 s.
  3. The condition under which an episode is recorded (asked; proposed: optional filter given at the start of a series: outcome, steps from-to, path at most or at least N times the shortest; off by default).
  4. How many recordings are kept; very long ones.
  5. The format of a recording in the database (to be measured).
  6. Starting from any step of a recording, a map from JSON: one episode or a series.
  7. Cleaning the database.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; discussion of seven decisions started
