# State: 0007-series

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
- The user confirms the draft and the proposals below; then `stages/spec-review.md`.

## Proposals in the draft, not yet confirmed by the user
- Cancel works in every state, so it also deletes `Completed` and `Failed` series. A `Failed` series cannot be resumed.
- Stop works on an `Interrupted` series; a resumed `Stopped` series goes to the end of the queue.
- A series in which every episode failed is `Failed`, also when it is shorter than the limit of 10.
- Results are saved in batches (at most 1 second or 1,000 results), not after each episode as in ADR 0003.
- Threads as an optional field of start and resume; at most 1,000,000 episodes; series ids are short numbers.
- Agreed for 0005: SignalR updates the tab every minute; proposed: also at once when the state changes.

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
- 2026-12-21: seven decisions agreed with the user (own ideas of the user: `Interrupted` waits for the user and holds the queue; Stop and Cancel are two commands; Cancel deletes everything); trial build and database measurements passed; draft written
