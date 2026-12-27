# Implementation 2: T-3, T-4

T-3 and T-4 are done. Nothing is committed.

## Changed
- T-3: `engineering/full-tests.ps1`, `.claude/skills/architect/scripts/batch.ps1`.
- T-4: `CLAUDE.md` (42 lines), `.claude/rules/tests.md`, agents `implementer` and `tester`, stages `test`, `review` (new section *Full run*, the only place that starts it) and `batch`, `SKILL.md` of the architect, `docs/architecture/overview.md`.
- `TODO-MEASURE` stands once, in `.claude/agents/implementer.md`: the minutes of both integration projects, run completely.

## Checked, in local clones outside the repository (removed)
| What | How | Result |
|---|---|---|
| Selection of `affected`: UI; `Decision` with and without classes; `SharedKernel`; `tests/Shared`; `brain-cases.md`; an integration test with and without its class; a new uncommitted test; UI and `Statistics`; `global.json`; an unlinked file, new and deleted; `Migrations`; `trainer.proto`; only documents | real script and real lists of tests, but build and test runs replaced by a stand-in | the projects and classes of requirement 39 |
| An unknown class, an empty `-Classes` | same | exit code 1 |
| A real `affected` with a failing new test in `Decision` and a good one in `Statistics` | real build and tests, two projects at once | exit code 1, `Decision` named, the output of each project in one piece |
| `run`, `check`: pass; skipped test; project without a test; killed run; project out of the solution only; project deleted with its line; unlisted project | real script, output of `dotnet test` simulated in the format of a real run | only the pass is accepted |
| `check` after a pass: documents changed, `brain-cases.md` changed | same | covered; refused |
| `merge` with a changed `brain-cases.md` and after a killed run | same | refused |
| `batch.ps1 merge` after a killed run; after a pass and a later change of documents | same | refused; merged |
| Unit tests at the commit of T-2 | real | 3,089 passed |
| `check-references.ps1`; `affected HEAD` in the working copy | real | no violations; nothing to test |

Not run: `full-tests.ps1 run` with the real tests, any integration test, `batch.ps1 merge` of a feature without any run. AC-48, 50 and 51 stay with the tester and the architect.

## Deviations and choices
- A change only in `tests/AiSandBox.UI.Web.UnitTests` now runs only that project (requirement 39: a changed test file runs its own project). Until now `Host.UnitTests` ran too. A change in `src/AiSandBox.UI.Web` runs both, as before.
- Classes named with `-Classes` always run, also when nothing changed. A change that belongs to no project runs everything, also when classes are named. This includes `ml/` and `compose.yaml`, as before.
- A file linked by only one of the integration projects (`brain-cases.md`), without a class, runs both completely, like a changed integration test.
- `run` refuses a project that is missing, unlisted or not in the solution before the tests start and records the refusal.
- `batch.ps1 merge` asks for a run that covers the tip also when a feature changes only documents. A pass of the commit it started from covers that.
- `tests.md` also got the rule of T-1 (shared server, own database per test), and that a new test project goes into the list of the script.

## For the architect
1. The hook `verify-build.ps1` says in a comment that the integration tests belong to the tester. Not touched, as told; its behavior is right.
2. `stages/implement.md` is not in the plan and unchanged. The implementer takes `base commit` of `state.md` when the delegation names no base, so name the last `affected passed` commit there.
3. My first clone failed (hard links across drives), so an incremental `dotnet build` and a list of tests ran in this working copy. No tracked file changed.
4. One command was denied, because it contained `git clean` for my own clone. The checks were then done with commits in the clone, without it.
