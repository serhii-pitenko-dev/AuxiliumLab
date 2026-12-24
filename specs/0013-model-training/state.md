# State: 0013-model-training

stage: implement       # spec | spec-review | preflight | plan | implement | test | review | done
status: in progress    # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: batch            # interactive | batch
branch: feature/0013-model-training
from: batch/2026-12-24-1139
reviewed commit:       # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 08aa81a39396bef034ee4d458b55f68fed7f8dfc
test round: 0          # max 6
review round: 0        # max 6
baseline: 1864 passed, all green (5 unit test projects)
updated: 2026-12-24

## Next step
- Implementer: round C (T-4, T-5), then D (T-6, T-7), E (T-8, T-9).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-26 | `docker compose up -d --wait`, start Host, menu *Training*, *New training*, *Start*, watch the page: it is obvious which map the model is learning on, how far it is and how well it does | pending |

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
