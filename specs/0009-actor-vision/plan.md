# Plan: 0009-actor-vision

Spec: `spec.md` (approved 2026-12-23), cases: `vision-cases.md`. Branch: `feature/0009-actor-vision` from `batch/2026-12-24-1139`, merged dependencies: none (0005 is in `main`, 0011 is in the batch branch).

## Decisions
- D-1 **Setting.** `EpisodeLimits.MinVisionRadius = -1`, `MaxVisionRadius = 100`, `WholeMapVision = -1` with a comment; `EpisodeSetup.DefaultVisionRadius = 5`. `int VisionRadius` in `EpisodeSetup`, `SeriesSettings`, `LiveRunSettings`, `PresetSettings`, right after `ActorSpeed` everywhere, also in the DTOs, the forms and the texts. `EpisodeSetupValidator` checks it. It is not in `WorldState`.
- D-2 **The rule, once.** `Domain/FieldOfView.cs`, internal: from the grid size, the opaque cells, the cell of the actor and a radius from 0 to 100 to the visible cells. Symmetric shadowcasting of requirement 2 with slopes as fractions of whole numbers (`long` or `int`, no `double`), floor and ceiling written for negative numbers. A row ends early when it is outside the circle or the grid. No recursion that depends on the size without a bound (at most 100 rows). Radius -1 never gets there: the callers handle the whole map.
- D-3 **Opaque.** From `GridObject.Transparent`, in an array of its own beside `closed`: *not passable* and *not transparent* are two properties, also when they are the same for blocks today.
- D-4 **Observation.** `World` gets the radius. `VisibleCells` keeps what it needs (shared cells, shared opaque cells, size, actor's cell, radius) and calculates the indexes of the visible cells at the first read of `Count`, the index or the enumerator, then keeps them. Nothing it reads changes after the constructor of `World`, so a late first read gives the cells of its own step. Two threads that read first at the same time may both calculate; the reference is published once complete. With -1 it is as today, without a list of indexes. Creating an observation allocates the same with every radius.
- D-5 **Viewing.** `ViewedEpisode` gets the radius. It stores the steps as today, without cells. `GetSteps` and `FindStateAfter` calculate the runs only for what they return, outside of the lock. The cell of the actor after a step: its change in this step, else `ActorPosition`. The same `FieldOfView` as for the brain.
  - Contracts: `CellRun(int Y, int From, int To)`; `ViewedStep` gets `IReadOnlyList<CellRun>? Visible` (null: the whole map); new `ViewedState(WorldState State, IReadOnlyList<CellRun>? Visible)` as the answer of `IGetLiveRunState` and `IGetRecordingState`.
  - The runs are made in one place in `Domain/`, by `y` and `from`, as long as possible.
- D-6 **Radius of a recording.** `IGetRecordingReader` reads it in the same query as the recording (`FoundRecording`), `Recording` gets `VisionRadius`, `RecordingKeeper` gives it to `ViewedEpisode`. So it is loaded, kept and dropped with the recording; no second cache and no second read. The live run takes it from its settings.
- D-7 **API.** `visionRadius` in `IEpisodeSettingsDto` and all DTOs that have `actorSpeed`; `OptionsDto.VisionRadius`. New `CellRunDto(int Y, int From, int To)`, `ViewedStepDto.Visible`, new answer `ViewedMapDto` (width, height, objects, `visible`) for both `state` endpoints. `MapDto` does not change (recording as a whole, ready map, request). `null` is written: Host has no `DefaultIgnoreCondition`.
- D-8 **Migration** `Vision`: `vision_radius integer` in `simulation.series` and `simulation.presets`: added as nullable, existing rows set (-1; 5), then `NOT NULL`. No default in the database and none in the model, so 0 is saved as 0. `Down` drops the columns.
- D-9 **Player.** `EpisodeMap` gets the runs of its step (`null`: whole map), so map and vision are one object and cannot belong to different steps. `EpisodeMap.From(ViewedMapDto)`; a move over kept steps takes `Visible` of the step that is then shown. Step 0 has no `ViewedStepDto`: the player keeps the runs of the initial state from the time it has read it, and reads the map of step 0 when it has not (a jump can overtake the first read).
- D-10 **Layer.** `MapVision.razor` (a `MapLayer`), one path with one rectangle per run, `M{column} {row}h{length}v1h-{length}z`. Order: floor, things, vision, actors, trail, labels. The colour of the actor becomes a CSS variable of `.map`, used by `.map-actor` and by `.map-vision` with `fill-opacity`; no second colour. The comment about 0009 in `MapView.razor` goes.
- D-11 **Switch.** *Show vision* is kept by the page like the pace, so it survives a new run on the same page and is on when a page is opened: a small class `PlayerView` beside `PlayerPace` (not in it: it is not about speed). The control is in `PlayerControls`. Disabled with radius -1. The tooltip does not depend on it.
- D-12 **Tooltip.** `(8,5) exit, not visible`; `(8,5) empty, not visible`.
- D-13 **Texts** in one place, used by the card, the panel of the figures and the line of the live run: *5 cells*, *1 cell*, *own cell only*, *whole map*. In the line of the live run: `vision 5 cells`.

## New packages, project references, migrations
- Migration `Vision` of Simulation (D-8). No packages, no project references.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None: the algorithm, its times and its pictures were checked with a throwaway program before the approval | - | - |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | Simulation, Domain | `FieldOfView` (D-2) with unit tests on the cases of `vision-cases.md` in 8 variants. The tests read the file of the spec itself (linked in the test project, not copied), with one parser in `tests/Shared` for all test projects | `Domain/FieldOfView.cs`, `tests/Shared/`, `tests/AiSandBox.Simulation.UnitTests` | requirement 2, `vision-cases.md`, `GridSize.cs`, `GridObject.cs` | AC-1, AC-2 | - |
| T-2 | Simulation, Contracts, Domain, Application | The setting (D-1), the lazy observation (D-3, D-4), the log lines of the start | `EpisodeLimits`, `EpisodeSetup`, `*Settings`, `EpisodeSetupValidator`, `World`, `VisibleCells`, `Episode`, `EpisodeRunner`, `LiveRunKeeper`, `SeriesRun`, `SaveLiveRunHandler`, `PresetList`, `Series` | the same files | AC-3 to AC-6, AC-9 | T-1 |
| T-3 | Simulation, Infrastructure; Migrations | Columns and migration (D-8) | `SeriesMapping`, `SavedPresetMapping`, `AiSandBox.Migrations/Simulation/Migrations` | migrations `Ui`, `DeleteEarlierSeries` | AC-9, AC-13 | T-2 |
| T-4 | Simulation, Viewing | Runs for viewing and the radius with the recording (D-5, D-6) | `ViewedEpisode`, `ViewedStep`, `ViewedState`, `CellRun`, `Recording`, `GetRecording*`, `GetLiveRun*`, `RecordingKeeper`, `SeriesReader` | the same files | AC-10, AC-16 | T-2, T-3 |
| T-5 | Api.Dtos, Host | D-7 | the DTOs with `ActorSpeed`, `CellRunDto`, `ViewedMapDto`, `ViewedStepDto`, both controllers, `OptionsController`, mappings, `EpisodeSettingsValidator` | the same files | AC-5, AC-9, AC-10 | T-4 |
| T-6 | UI | Field *Vision radius* with the hint that -1 is the whole map; texts (D-13); requests | `EpisodeSettings`, `EpisodeForm`, `EpisodeSettingsFields.razor`, `RunPage.razor`, `ShownLiveRun`, `BatchRow`, `LiveRunTexts`, `SeriesTexts`, `ApiClient` | the same files | AC-12 | T-5 |
| T-7 | UI, player | D-9 to D-12 | `EpisodeMap`, `EpisodePlayer`, `IEpisodeSource` and its two sources, `MapView.razor`, `MapVision.razor`, `MapPointer.razor`, `MapTexts`, `PlayerControls.razor`, `PlayerView.cs`, `PlayerMap.razor`, `EpisodePlayerView.razor`, both pages, `app.css` | the same files, `MapThings.razor` | AC-11, AC-14 | T-5 |
| T-8 | Docs | `overview.md`: vision in Simulation and in the flow of viewing; `.claude/rules/simulation.md`: visible cells only on reading, one place for the rule. The glossary already has its terms: check, change nothing that is right | the two files, `glossary.md` | requirement 12 | requirement 12 | T-7 |

## Test tasks (tester)
| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | unit | AC-1, AC-2 | The independent check uses the lines of sight of `vision-cases.md` and no code of the engine. Prove that the tests find errors: change one sign or one comparison of `FieldOfView`, see red, restore |
| TT-2 | unit | AC-3 to AC-6 | Late first read; count, index and enumeration agree |
| TT-3 | unit, integration | AC-8, AC-9, AC-13 | A schema fixture of the version with 0011. Radius 0 after a read from the database and after a resume |
| TT-4 | unit, integration | AC-10, AC-16 | Raw JSON, not only DTOs; database stopped; deletion during the load |
| TT-5 | unit (bUnit) | AC-11, AC-12 | A jump to a step before the initial state was read, then back to 0 |

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-14 | Architect | Host and Compose database, built-in browser: live run 30x30 with defaults, play, step back, *Go to step*. Then 8 or more valid cases of `vision-cases.md` as recordings through the API, opened at step 0; a script reads the runs from the path of the layer | The visible part follows the actor; the tinted cells are those of the pictures |
| OC-2 | AC-7 | tester, last step of the test round, after the Architect has announced it | Measurement, see below | Limits of AC-7 |

**Measurement OC-2** (about 5 minutes). Release build, outside of the repository's projects or as a temporary test that is removed afterwards. A ready 100x100 map without blocks.
1. Steps of the Random brain with the radii -1, 5 and 100: warm-up, then at least 100,000 steps each, 5 rounds in turn, the median of the rounds counts. **Pass**: each median is below 2 µs per step and the allocated bytes per step are equal (rounded to whole bytes).
2. A recording of 100,000 steps (10,000 turns of 10 steps, from a scripted decision service that never stays and never reaches the exit; Random cannot make so many, because *stay* ends its turns), opened at its last 100 steps with radius 100 and with -1, each 5 times from a cold keeper. **Pass**: the difference of the medians is at most 1 second. No cells of other steps are kept: the memory after the opening differs by less than what the cells of 1,000 steps need, and the code is read for it.
3. For the report only: time and memory per step of a brain that reads all its cells, radii 5, 20 and 100.

The limits are far from the expected values, so no pairs of builds are needed. Processor load over one minute before the start below 10%, otherwise `undecided`.

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-15 | Start Host, open *Run*, 30x30 with the default radius, play and watch | The tint is easy to see and light enough: blocks, exit, trail and actor can be told apart in it |

## Review focus (reviewer)
- `FieldOfView`: whole numbers only, floor and ceiling of negative values, ends of the range, the circle for opaque cells.
- Laziness: nothing is calculated for the Random brain, for `Append` or under a lock; nothing is kept for a whole episode.
- One rule: no second calculation of vision in Host, UI or the viewing.
- The radius in every place where the speed is; no default in the database or in the EF model.
- Player: vision and map of the same step in every way, also step 0 and late answers.
- ADR 0002 (boundaries), ADR 0003 (migrations), ADR 0004 (queries), ADR 0005 (UI).

## Risks
- A sentinel value: EF treats 0 as *not set* only when the model has a default. D-8 has none; AC-9 proves it.
- Existing tests that read all cells of an observation (`TextWorld`, `ShortestPathTests`, `EpisodeStateTests`, `SeriesRecordingsTests`) need radius -1, because the default is now 5.
