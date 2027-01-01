# Plan: 0024-external-reviews

Spec: `spec.md` (approved 2027-01-01). Branch: `process/0024-external-reviews` from `main`, merged dependencies: none. Done by the Architect alone (requirement 24): no implementer, tester or reviewer, no change of the program, so no build, no test run and no full run.

## Decisions
- `scripts/external-review.ps1 <id> [-TimeoutSeconds <n>]`, default 1800. Only these two parameters, because the permission rule allows any arguments. The id is checked in the script, not by `ValidatePattern`, so that every refusal ends with 1 and a reason.
- `codex` is found on the `PATH` as an application and started with `exec --json -C <repository> -s read-only -c approval_policy=never -o <temporary file> -`. The request goes to its standard input as the unchanged bytes of the file.
- The temporary answer is `.review/<id>-response.<random>.tmp`, in the same folder, so that the final rename cannot leave half a file. The events of Codex go to `.review/<id>-events.jsonl`, its errors to `.review/<id>-errors.log`; a new start replaces both. They show why a review failed.
- On the time limit the whole process tree is ended (`Process.Kill($true)`). The time limit also covers sending the request and reading the output.
- Model, effort and limits come from the session file `~/.codex/sessions/**/*<thread id>.jsonl`; the id is in the first event. A missing value is printed as `unknown` and is no failure.

## New packages, project references, migrations
- None.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None | | |

## Integrations
None (the program is not changed).

## Implementation tasks (Architect)
| Id | Task | Files | Serves |
|---|---|---|---|
| T-1 | Script | `scripts/external-review.ps1` | 14 to 16; AC-1 to AC-6 |
| T-2 | Template of all other requests | `templates/external-review-prompt.md` | 8, 12, 13 |
| T-3 | Triggers, budget, procedure and results; the ban during a batch is replaced | `codex-review.md` | 1 to 10, 13, 17, 18, 20 |
| T-4 | Repeated findings, Flow, Blockers, Git, Boundaries: short, with links to `codex-review.md` | `SKILL.md` | 3 to 7, 23 |
| T-5 | ML part and the rule when it is sent | `templates/spec-review-prompt.md`, `stages/spec-review.md` | 2, 11; AC-8 |
| T-6 | Batch: reviews about defects are allowed, run summary names them | `stages/batch.md`, `templates/run-summary.md`, `templates/batch-permissions.json` | 18 to 20; AC-10 |
| T-7 | Field `external review` | `templates/state.md` | 9, 17 |
| T-8 | Section *Other reviews* with the condition of ten rows | `docs/review-log.md` | 21, 22 |

## One-off checks (Architect)
| Id | Covers | Steps |
|---|---|---|
| OC-1 | AC-1 to AC-5 | a stand-in `codex.cmd` in the scratch folder, first on the `PATH`; test ids in `.review/`, removed afterwards |
| OC-2 | AC-6 | one real review in the background; uses a few percent of the 5-hour limit |
| OC-3 | AC-7, AC-9 | walk through the changed files case by case; search for contradictions |
| OC-4 | AC-8, AC-10 | put two requests together and compare; compare the permission list with `main` |

The results go into `reports/test-1.md`.

## Manual checks (user)
None. For a batch the user adds the new line of `templates/batch-permissions.json` to `.claude/settings.local.json`.

## Risks
- This branch changes conditions that end a stage and permissions. By the new requirement 3 it needs no workflow review, as long as everything in it is described by the reviewed spec; the comparison is made before the merge.
