# Plan: 0015-larger-maps

Spec: `spec.md` (approved 2026-12-25). Branch: `feature/0015-larger-maps` from `batch/2026-12-25-1710`, merged dependencies: none (batch: 0010 is in the batch branch).

## Decisions
- D-1. `EpisodeLimits.MaxWidth` = 150, `MaxHeight` stays 100. Everything that uses the constants follows (validators, options, ready maps: at most 15,000 objects). No number 100 or 150 is written a second time.
- D-2. `ModelInput` gets its own constant `SizeUnit = 100` (float) for width and height; it no longer reads `EpisodeLimits`. The version of the input stays 1.
- D-3. `TrainingStageSettings(int Width, int Height, int Episodes, int MaxTurns)`. `TrainingSettings.LargestMap`, `TrainingLimits.SideStep` and `MaxSide`, `CreateDefaults` and `DefaultTurnsPerSide` (as an option of the API) disappear. New in `TrainingLimits`: `MinStages` 1, `MaxStages` 10, `MinWidth` 10, `MaxWidth` = `EpisodeLimits.MaxWidth`, `MinHeight` 10, `MaxHeight` = `EpisodeLimits.MaxHeight`, `DefaultWidth` and `DefaultHeight` 30.
- D-4. One calculation: public static class `ProposedStages` in `Simulation/Contracts` (constants and pure calculation, like `TrainingStageSettings.CreateDefaults` before): `Create(width, height, actorSpeed)` and `GetDefaultTurns(width, height, actorSpeed)`. Used by `Training.Create` (no stages), by the mapping of Host (omitted episodes and turns), by the validator of Host and by the new endpoint. Whole numbers only: a side is `Max(10, (2 * side * k + n) / (2 * n))`, turns are `Min(20 * longer side, 20,000 / speed)`.
- D-5. The validators check the speed before anything divides by it: with a speed, width or height that is missing or outside its limits the turns of a stage are not calculated, and only the real error is answered (400, never 500). Checks of the list are in this order: number of stages (one error for the list), each row, turns x speed. Host and Simulation name the same field.
- D-6. The *largest stage* is found in one place in Simulation (most cells, the first of several) for the name of Host. The UI needs it too, for the default name, on the values in the form; it has its own small function, because it works on fields that can be empty. Rows with an empty or invalid size are passed over; when none is left, the name is without a size (`PPO b20 r5`). That name is only shown, never sent.
- D-7. `GET /api/trainings/proposed-stages`: action of `TrainingsController`, query DTO with a FluentValidation validator, no database and no trainer. The literal route wins over `{id}`. Answer: a list of `ProposedStageDto` (`width`, `height`, `episodes`, `maxTurns`).
- D-8. Options of a training: `width`, `height` (limits with the default 30), `stages` (limits 1 to 10), instead of `largestMap`, `sideStep` and `defaultTurnsPerSide`.
- D-9. Migration `TrainingStageSize` of Simulation: `width` and `height` from `side` in SQL, then `side` and `largest_map` are dropped; no default value stays on the new columns. `Down` restores `side` from the width and `largest_map` from the largest width, and says in a comment that it loses heights.
- D-10. The trainer declares its inputs as 0 to 1.5, with a named constant and the reason. Nothing clips or scales the numbers. No change of the `.proto`.
- D-11. UI form: `TrainingForm` has one mutable list of `TrainingStageFields`; a row is identified by its object (`@key`), never by its index or size. The form remembers which row objects it has sent and in which order; an error `stages[i]...` belongs to the i-th sent object.
- D-12. The size for the proposal and its fields are outside of the check of the form: a wrong size there disables *Propose stages*, but never hinders *Start*. The same for a speed that is not valid.
- D-13. *Episodes per stage*: a flag "set by the user" is raised when a changed valid value is applied, and stays raised, also when the first number comes back. A proposal then gets this number. A value that is still in the focused field when *Propose stages* is pressed counts too.
- D-14. A late answer of a proposal never overwrites: there is at most one request, everything that could change rows is locked until its end. The first list is polled like the options (`untilSuccess`).
- D-15. The text of a stage is made in one function of `TrainingTexts` (`2. 50x10`), one of a size (`50x10`). Host logs number, width and height.
- D-16. The database of the user (Compose) is not migrated in this run: until the user merges, the Host of `main` must work with it. The one-off checks use a PostgreSQL container of their own, which is removed afterwards.
- D-17. The files of the UI for the size of a map (`MapGeometry`, `CellSet`) have no limit of 100; only AC-11 decides whether the player needs a change.

## New packages, project references, migrations
- Migration `TrainingStageSize` (Simulation). No packages, no references.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None | - | - |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| Trainer (exists, spec 0013) | gRPC | `contracts/trainer.proto`, unchanged |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | Simulation Contracts, Decision Domain | D-1, D-2; comments that name 100 | `EpisodeLimits.cs`, `ModelInput.cs` | their tests | AC-1, AC-3, AC-4 | - |
| T-2 | Simulation Contracts, Domain, Application, Infrastructure | D-3 to D-6, D-15 (log): stages as a list, proposal, checks, name, games with width and height | `StartTrainingCommand.cs`, `TrainingLimits.cs`, `TrainingSettings.cs`, `TrainingStageSettings.cs`, `ProposedStages.cs` (new), `Training.cs`, `TrainingSettingsValidator.cs`, `TrainingGames.cs`, `TrainingLog.cs`, `TrainingMapping.cs`, `TrainingStageMapping.cs` | - | AC-5 to AC-8, AC-10 | T-1 |
| T-3 | Migrations | D-9 | `Simulation/Migrations/*TrainingStageSize*`, snapshot | `Training` and `Vision` migrations, `.claude/rules/migrations.md` | AC-8 | T-2 |
| T-4 | Api.Dtos, Host | D-5, D-7, D-8: DTOs, validators, mapping, endpoint, options | `StartTrainingDto.cs`, `StartTrainingStageDto.cs`, `TrainingDto.cs`, `TrainingStageDto.cs`, `TrainingOptionsDto.cs`, `ProposedStageDto.cs` and query DTO (new), `TrainingMapping.cs`, `StartTrainingDtoValidator.cs`, validator of the query (new), `OptionsController.cs`, `TrainingsController.cs` | - | AC-1, AC-5, AC-6 | T-2 |
| T-5 | ml | D-10 | `ml/trainer/games.py`, `ml/tests/test_games.py` | `ml/trainer/learner.py` | AC-13 | - |
| T-6 | UI | D-11 to D-14: form and page *New training* (requirement 10) | `Features/Training/Start/*`, `Api/IApiClient.cs`, `ApiClient.cs` | `CommandSender.cs`, `Refusal.cs`, `LimitedNumberField.razor`, `PollingComponent` | AC-9 | T-4 |
| T-7 | UI | D-15: number and size of a stage on the page of a training, in the list, in errors; *Largest map* leaves the settings of a training | `TrainingTexts.cs`, `Details/*`, `List/TrainingsPage.razor` | - | AC-10 | T-4 |

Existing tests are adapted by the implementer with the task that breaks them. Docs (requirement 12) are written by the Architect.

## Test tasks (tester)
| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | unit | AC-1, AC-6 | Host API: each limit value and one beyond, the place of the field, also with the trainer off; combinations of two errors (speed 0 and omitted turns, missing width and omitted turns) are 400 |
| TT-2 | unit | AC-2 | Expected values from the code of the base commit: export it with `git archive` into the scratch folder, make the hashes there (seeds 1 to 1,000, 100x100 and 30x30, block share 20 and 50, SHA-256 over the ordered objects), store them as a file in the test project with a comment how they were made |
| TT-3 | unit | AC-3 | The hand-written inputs of 0013 unchanged; width 100, 101, 150; window at the right edge of 150x100 |
| TT-4 | unit + integration | AC-4 | 300 maps of 150x100, shortest path against an independent search; GoRight; recording read in pages with a jump back; 150x1 with radius 100 and -1; ready map with 14,998 blocks saved, read, played; 15,001 objects 400 |
| TT-5 | unit | AC-5 | The table with literal expected stages, 10x50; all sizes with speed 1 and 10 against the check of a training |
| TT-6 | unit + integration | AC-7 | Scripted trainer; the results of equal sizes apart; end by the threshold, also after a reload |
| TT-7 | integration | AC-8 | Database at the migration before, filled by SQL with the four trainings, then the migration; model chosen and the same episode; repeated start with an old key |
| TT-8 | unit (bUnit) | AC-9 | As the criterion says; also D-12 and a value still in the focused field (D-13) |
| TT-9 | unit | AC-10 | Page, list, error, lines of the log; error before the first stage |
| TT-10 | trainer (unittest, in the image) + .NET | AC-13 | 1.01 and 1.5 first, in the middle and at the end of an episode; exported model in Host and in Python; a stage with more games after one with fewer |

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-11 | Architect, announced to the user right before and after (about 2 minutes, computer quiet) | Host in Release with a database of its own (D-16); a recorded episode on 150x100 with more than 300 steps; browser 1700 x 950, radius 5, 5 steps per second, no pause; time from step 1 to step 301 with `performance.now()`; screenshot | whole map with its corners visible, cells square, no scrolling; at most 63 seconds |
| OC-2 | AC-12 | tester | Real trainer (container of this branch, a tag of its own) and Host with a database of its own; stages 25x10 (default turns) and 150x100 (300 turns), 100 episodes each; then a live run on 150x100 with the model | `Completed`; the live run plays steps |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| none | - | - |

## Review focus (reviewer)
- Requirement 2 and 3: nothing changes for old maps and saved models. Any other place that used the limit 100 as a unit or as the size of a buffer.
- D-5: no division by zero and no 500 for a combination of wrong values; Host and Simulation agree on field and rule.
- D-9: the migration on real data; nothing recalculated.
- D-11, D-13, D-14: identity of rows, errors after rows are added or removed, no late answer.
- ADR 0003 (migrations), 0005 (UI), 0006 (trainer).

## Risks
- 150x100 with radius 100 is the largest view so far; AC-11 uses radius 5. A slow case there is reported, it is no criterion.
