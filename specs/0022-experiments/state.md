# State: 0022-experiments

stage: done
status: waiting for user
mode: interactive      # interactive | batch
branch: feature/0022-experiments
from: main             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: 294d320 # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 4e9eab5b9b16a85c4fc12c99db505371aaceb264   # HEAD after the dependency merges; the reviewer diffs against it
test round: 4          # max 6
review round: 3        # max 6
baseline: 3702 tests in 6 projects, all green
updated: 2027-01-02

## Next step
- AC-28 by the user, after the holiday period; then `status: complete`. It needs the migration of the local database (backup and a yes of the user first).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | test 1 | major | AC-26: with Shift+Tab the focused cell of the table is hidden under the fixed first column (form, and headers and links of the experiment page) | fixed |
| TD-2 | test 1 | minor | Requirement 7: the text *One start seed for all variants* wraps away from the seed field | fixed |
| TD-3 | test 1 | minor | Looks: state and time left run together, 1 px trace left of the fixed column, *Add setting* lower than its neighbour | fixed |
| TD-4 | test 2 | minor | A wrong text in *Seed* disappears when *Several variants* is switched (caused by the fix of TD-2); fix and test are proposed in `reports/test-2.md` | fixed |
| RV-1 | review 1 | major | The value of the enemies varies and the common value is emptied: the other settings of the enemies are not shown and not sent, Host takes its defaults (`reports/review-1.md`) | fixed |
| RV-2 | review 2 | minor | A negative common value of the enemies, set with the switch off, still removes their rows (`reports/review-2.md`, with a fix) | minor-left |
| TD-5 | full run | major | 14 older migration tests expect one migration less, and five of them do not know the columns `experiment_id` and `variant`. Tests only | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-28 | New training with *Several variants* on, 3 or 4 variants and two settings; then the page of the experiment: the form is not overloaded, the table is clear | pending (postponed by the user on 2027-01-02) |

## Blocker
- None / reason, stage, what the user must decide.

## Log
- 2026-12-31: discussed with the user, draft written outside the repository (0021 is being tested there)
- 2026-12-31: user has the Russian text and asked for the review; written by claude-opus-5-6, effort medium; request sent to a new Codex session
- 2026-12-31: review by gpt-6.3-astra (high): 21 findings, 17 accepted, 4 partly; spec updated, waits for the approval of the user
- 2026-12-31: approved by the user, with the list of rows for the review log
- 2027-01-01: 0021 is merged; spec, review and queue row committed on main
- 2027-01-01: started by the user with `/architect 0022`. Preflight without FAIL (WARN: ports, Playwright not configured)
- 2027-01-01: plan written; the assumptions of the spec are confirmed by reading the code, see Feasibility checks in `plan.md`
- 2027-01-01: plan confirmed by the user ("Давай, запускай разработку"), also that AC-26 is checked only in the light theme, because the UI has no dark one. Not covered: merge into `main`, push, migration of the local database
- 2027-01-01: T-1 to T-3 done (`reports/implement-1.md`); build, references and 3788 unit tests green, 77 integration tests of six classes passed. Accepted: all deviations of the report. For TT-3, TT-5: the section "What my tests do not prove yet" (real transactions against each other, Host down between the two steps, retry after a taken name). For T-5: `ApiExceptionHandler` does not map the new codes yet
- 2027-01-01: T-4 and T-5 done (`reports/implement-2.md`); build, references and 3875 unit tests green, 90 integration tests of six classes passed. Accepted: all deviations. Requirement 19: R is 0 only while the last stage is finishing; with stages waiting it is the time of the whole training. For TT-3: the page and the list on PostgreSQL (snapshot), a repeated start and the 409 answers through HTTP with the real commands, a deleted model at a cell
- 2027-01-01: T-6 and T-7 done (`reports/implement-3.md`); build, references, 1247 UI unit tests green; the implementer ran all affected tests, green. Accepted: all deviations. For T-14: `.claude/rules/frontend.md` names two starts that are sent again, the start of an experiment is the third
- 2027-01-01: T-8 done (`reports/implement-4.md`), no existing test file changed; build, references, 1278 UI unit tests green; the implementer also compared 1,500 random forms of old and new code, equal. Decided for T-9: a cell of the radius keeps its value from before a model (AC-5), the common field stays as it is; the common values decide which rows are possible, an empty or 0 value of the enemies in a cell is only an error; the reward at half way is shown as a range too
- 2027-01-01: T-9 and T-10 done (`reports/implement-5.md`); build, 1359 UI unit tests green; the implementer ran all affected tests and the reference check, green. One existing test file changed: `SettingsOfPagesTests` lists the new switch. Accepted readings: a row of the enemy value needs a common value above 0 to be added, an emptied one keeps the rows; a range with an unknown value is unknown. **To tell the user at the end:** games are shown as *2 to 5* by requirement 5 (lowest, then highest), while the example in AC-6 is written *5 to 2*
- For OC-2: the table with 10 variants in the browser (scrolls in itself, fixed first column, narrow window, keyboard), typing speed with many rows by feel
- 2027-01-01: T-11 to T-13 done (`reports/implement-6.md`); build, 1415 UI unit tests green; the implementer ran all affected tests before its last edit in the UI, green. Accepted: steps to the exit sort like the success; own sort buttons instead of `MudTableSortLabel`, which has no keyboard and no `aria-sort`; a first click on success and stages begins with the largest value. For OC-2: table of the experiment page, sort headers by keyboard
- 2027-01-01: T-14 done (`reports/implement-7.md`), implementation complete; 1415 UI unit tests green, affected tests green (implementer). The rules `simulation.md` (order of the locks) and `host-api.md` (`TrainerNotAvailable`) follow the code now
- 2027-01-01: test round 1: no defects; all `test` criteria and OC-1 pass (`reports/test-1.md`). affected passed: 64bb13b15c60b12d3f7feb127c7ab450532c6a07. OC-2 still open
- 2027-01-01: OC-2 done in the browser (`reports/test-1.md`, section OC-2): passes except TD-1; 10 real trainings through the UI
- 2027-01-01: test round 2 (`reports/test-2.md`): TD-1 to TD-3 fixed, TD-4 (minor) new. affected passed: fd4755ff09a34dbeab92e21620a07fb462773072
- 2027-01-01: TD-4 fixed (`reports/implement-9.md`) with the test `WrongSeedStaysAfterTheSwitch`, which failed before the fix. affected passed: 9fbb37873a37adeb66eaf4812b0107d1184cc7f6 (base 64bb13b, `TrainingStorageTests`, exit 0, run by the Architect). The scratch Host and its database container are removed
- To tell the user at the end: games are shown as *2 to 5* (see above); only the light theme was checked; AC-28 needs the migration of the local database (backup and a yes first) or a scratch Host
- 2027-01-02: the user said to go on ("Продолжаем имплементацию.")
- 2027-01-02: review round 1: changes required, RV-1 (major)
- 2027-01-02, the user: no manual tests until the holiday period has ended; AC-28 stays pending and does not hold up the work. Decision card of the coordinator, answered by the user: until Monday 2027-01-04, 01:00, finished specs (0022, 0017, 0018) may be merged and pushed without a separate question, only after an approved review and a full run without errors. Not covered: the migration of the local database
- 2027-01-02: RV-1 fixed (`reports/implement-10.md`). Accepted: with the value of the enemies in the table a change to *Hero* sets an empty common value to 1, as the other modes do
- 2027-01-02: test round 3 (`reports/test-3.md`): RV-1 fixed, no new defects. affected passed: d145dc070694b0c29d660dae0b5f9348dd331999
- Outside this feature, seen by the tester with a standing clock: two equal error notifications with exactly the same time make `NotificationDrawer.razor` throw (`@key="entry"`). Not changed here; tell the user
- 2027-01-02: review round 2: approve. RV-2 (minor) stays open
- 2027-01-02: full run on cdfa75a: 14 of 4480 failed, all on the count of applied migrations (TD-5), log in `.git/full-tests/`. The affected runs had not included these classes (`-Classes TrainingStorageTests`). Numbers raised by one by the Architect
- 2027-01-02: TD-5: the columns are added to the shared list `SavedRows.LaterColumnsOfTrainings` (renamed). Affected tests, base 4e3b5f6, `MigrationRunnerTests` and the 9 changed classes: exit 0, 28 passed; after it only a comment changed
- 2027-01-02, the user again in the project chat, on merge and push of 0022: "1-й и 2-й пункт я подтверждаю сразу все. Заранее."
- 2027-01-02: review round 3: approve. Full run on 294d320: exit 0. Done except for AC-28, which the user has postponed; merge and push as approved by the user
