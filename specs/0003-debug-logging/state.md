# State: 0003-debug-logging

stage: spec-review            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for external review  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch:                # feature/NNNN-short-name, from main plus merged dependency branches
base commit:           # HEAD after the dependency merges; the reviewer diffs against it
test round: 0          # max 6
review round: 0        # max 6
baseline:              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-21

## Next step
- The user gives `.review/0003-request.md` to ChatGPT and puts the answer into `.review/0003-response.md`; then record the decisions (`stages/spec-review.md`, step 3). Branch `architecture/logging-to-file` (ADR 0003, rules, overview, queue wording) waits for the user's go-ahead to merge.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-21: created; decisions agreed with the user: own logs only, file only (no error records in the database), level switched in `appsettings.json`; draft written
- 2026-12-21: draft handed to external review
