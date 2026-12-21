# State: 0001-solution-skeleton

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: complete  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0001-solution-skeleton    # from main, no dependency branches
base commit: a6e0d8d93ee67c85cb777326c99f9d60a2ed9a24    # the reviewer diffs against it
test round: 1          # max 6
review round: 2        # max 6
baseline: 0 unit tests (no solution yet)
updated: 2026-12-21

## Next step
- None. Merged into main on 2026-12-21; the push waits for the user.

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| RV-1 | 1 | minor | AC-20 "unset" case reads the machine environment | fixed |
| RV-2 | 1 | minor | implementer.md and ADR 0001 do not mention the reference checker in the hook | fixed |
| RV-3 | 1 | minor | overview diagram has no Host -> SharedKernel edge | fixed |
| RV-4 | 1 | minor | tests.md forbids network, the AC-24 test uses loopback | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-8 | Host running, open http://localhost:5080/: shows `API: Healthy` | confirmed 2026-12-21 |
| AC-9 | Same page, F12, Network: block `/api/health`, reload: shows `API: unavailable` | confirmed 2026-12-21 |

## Blocker
- None.

## Log
- 2026-12-20: created; scope agreed (no Integrations.AI; Migrations in 0002; Host serves Web; no architecture test library: own reference checker + reviewer checklist; analyzers on; AppException -> 400); spec.md draft written
- 2026-12-20: spec agreed with the user; review request written to .review/0001-request.md
- 2026-12-20: ChatGPT round 1 (SR-1..SR-11) recorded; 6 accepted, 5 partly accepted, 0 rejected; spec.md updated
- 2026-12-20: ChatGPT round 2 recorded (SR-5, SR-6 agreed; SR-9, SR-11 disputes accepted; SR-12, SR-13 new, accepted) plus a repository audit; workflow fixes merged into main (5bedfd7); spec.md updated: MTP runner fixed, checker in engineering/, AC methods, AC-24/25, feasibility checks F1-F3
- 2026-12-20: spec approved by the user; next stage preflight
- 2026-12-21: preflight passed, no FAIL; .NET SDK 11.0.101 installed; WARN only for items that do not exist yet (global.json, database, ports, Playwright, solution, unit tests)
- 2026-12-21: feasibility checks F1-F3, A2, A3 confirmed in a scratch solution; plan.md written, waiting for the user
- 2026-12-21: plan approved by the user; implementer started on T-1..T-7
- 2026-12-21: T-1..T-7 implemented, rechecked by the Architect (build 0 warnings, 6 tests green, checker clean); T-8, T-9 done; blocker: requirement 3 packages (NU1510)
- 2026-12-21: blocker resolved: the user chose to remove the two packages (NU1510); spec.md reopened for requirement 3 and the package constraint only, amended and set to approved again on the user's word; test round 1 started
- 2026-12-21: test round 1 passed: 21 tests, 10 of 10 runs green, all one-off checks passed, no defects; Architect reran the suite 3 times, green; AC-8 and AC-9 wait for the user
- 2026-12-21: AC-8 confirmed by the user; the user reviews the code, no push until they say so
- 2026-12-21: AC-9 confirmed by the user; all manual checks done
- 2026-12-21: AiSandBox.Web renamed to AiSandBox.UI.Web on the user's decision; spec.md reopened for the name only and set to approved again; "Web" stays as the short name in the documents; reports keep the old name
- 2026-12-21: AiSandBox.Api.Contracts renamed to AiSandBox.Api.Dtos on the user's decision ("contracts" too vague, also the name of the context folders); spec.md reopened for the name only and set to approved again; reports keep the old name
- 2026-12-21: the user reviewed the code, no more comments; no push today until the user says so; review round 1 started
- 2026-12-21: review round 1: approve, 4 minor findings (RV-1..RV-4); feature done; POST on a GET-only API path returns 404 instead of 405, to decide in 0004
- 2026-12-21: the user asked to fix the minor findings and review again; RV-1..RV-4 fixed by the Architect (one test line and documents), 21 tests green, also with OTEL_EXPORTER_OTLP_ENDPOINT set on the machine; Visual Studio launchSettings.json of AiSandBox.UI.Web deleted with the user's consent; review round 2 started
- 2026-12-21: review round 2: approve, RV-1..RV-4 fixed, no new findings; feature done
- 2026-12-21: merged into main locally on the user's word, not pushed; follow-up: process/ui-checks
