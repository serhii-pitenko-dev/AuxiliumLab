# Plan: 0010-ui-improvements

Spec: `spec.md` (approved 2026-12-25). Branch: `feature/0010-ui-improvements` from `batch/2026-12-25-1710`, merged dependencies: none (all in `main`).

## Decisions
**Explored cells (requirements 7, 8)**
- D-1 New `Domain/ExploredCells.cs` in Simulation, owned by `ViewedEpisode` (one per kept episode, so it lives and goes with it). It keeps one `int` per cell (the step in which the cell was first seen, 0 for the initial state), which cells the actor has stood in, the last step it went through and the cell of the actor there. It goes forward over the steps only when a reader needs a later step, and calculates a view only for a cell in which the actor has not stood before. An internal counter of the calculated views is for the tests.
- D-2 It has its own lock, never the `gate` of `ViewedEpisode` and never one that `Append` takes: a live run does not wait for a reader. Several readers wait for each other; the values up to the asked step are final, whoever went further before.
- D-3 `explored` after step n: cells first seen in a step <= n. `newlySeen` of step n: cells first seen in exactly n. A page of steps is answered with one pass over the cells, not one pass per step. Both as runs with `FieldOfView.ToRuns`, empty lists when there is none, null only with `EpisodeLimits.WholeMapVision`. `Visible` stays calculated per answered step as today.
- D-4 Contracts: `ViewedState` gets `Explored`, `ViewedStep` gets `NewlySeen`; DTOs `ViewedMapDto.Explored`, `ViewedStepDto.NewlySeen`. The format of recordings does not change.
- D-5 UI: `EpisodeMap` gets the explored cells as an immutable set (bits per cell). A move forward adds `newlySeen` of the passed steps, a move back takes them away; a jump takes `explored` of the answer; the kept initial state has its own. The object stays the same when nothing changes, so that the layer is not drawn again.
- D-6 Drawing: grey = explored without the visible ones when *Show vision* is on, else all explored. It is a layer of its own directly on the white floor, under the grid lines: `MapFloor` is split into the floor and the grid with its border. The cells that are visible now are not under the grey, so they look as today.
- D-7 `PlayerView.IsExploredShown`, on at first, next to `IsVisionShown`; same rules for the radius -1.

**Forms (requirements 1 to 4)**
- D-8 `LimitedNumberField` and `SeedField` get a compact mode with a short label, the full label (tooltip and `aria-label`), and `HelperTextOnFocus` for the range. A hint that says why the field is locked, or that data is missing, is always shown. Under each compact field there is a reserved place of fixed height for hint and error, so nothing moves; a text that does not fit is cut and has a tooltip. Forms that are not compact stay as they are (Training, recording filter).
- D-9 `EpisodeSettingsFields` has two forms with a slot between them (Run: seed) and a slot after them; its `<form>` elements have `display: contents`, so that all fields are items of one flex container of the page, in the order of the document (tab order). Two forms and slots outside of them, because an error in the seed or in the number of episodes must not hinder *Save as preset*, and an error of the pace must not hinder *Run*. `ValidateAsync` checks both.
- D-10 Run: a forced line break after the seed. Start series: no break; the slot at the end has episodes, threads and, when it is not common, the seed.
- D-11 Short labels: Width, Height, Blocks % (*Block share, %*), Turns (*Maximum turns*), Speed (*Actor speed, steps per turn*), Radius (*Vision radius*), Steps/s (*Steps per second*), Pause, s (*Pause between turns, s*), Fastest (*As fast as possible*; may stay whole when it fits). The implementer may lengthen them when there is room.
- D-12 A shared component `PaceFields` for speed, pause and *as fast as possible* at the player and in the settings of Run. Both work on the one `PlayerPace` of the page, which raises an event for every valid value set by the user. Each place takes over the value then, also over an invalid text in its field. `PlayerPace` is applied to the player when it is created (before `Play`), and at every change.
- D-13 *Save as preset* and *Delete preset* are icon buttons with tooltip and `aria-label`; the delete keeps its busy state and its colour.

**The rest**
- D-14 Journal: strictly a quarter; under the map as soon as a quarter of the width would be less than 18rem, or three quarters less than 26rem. Done with flex only, no scripts.
- D-15 `Comparison` sorts the ids ascending before it asks; API, table and the text of the selection stay.
- D-16 `TrainingForm`: *Episodes per stage* has its own value and the last one that was applied. It is applied when the field is left or *Enter* is pressed, not at every press of an arrow. The name: a private own name, null while it is the default; what the field shows is the own name or `NameOfHost`; the DTO gets only the own name.
- D-17 The remark of requirement 10 is one constant in `TrainingTexts`, shown under the table of the stages of New training and under `StageProgress`.
- D-18 `UiTheme`: `Primary` and `AppbarBackground` from one constant `#0078D4`. The colour that explored cells get is in `app.css` with the other colours of the map.

ADRs: 0005 (UI). No ADR changes: views stay calculated on request and are not stored.

## New packages, project references, migrations
- None.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None | | |

## Integrations
None.

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | Simulation, Api.Dtos, Host | D-1 to D-4 with unit tests of `ExploredCells` through `ViewedEpisode`, mapping in Host | `Domain/ExploredCells.cs` (new), `Domain/ViewedEpisode.cs`, `Contracts/ViewedState.cs`, `ViewedStep.cs`; `ViewedMapDto.cs`, `ViewedStepDto.cs`; `Host/Series/StepMapping.cs` | `Domain/FieldOfView.cs`, `ViewedEpisodeTests.cs` | AC-7, AC-9 | - |
| T-2 | UI player | D-5 to D-7: set of cells, moves, layer, switch | `Features/Sandbox/Player/*`, `app.css` | `EpisodePlayer.cs`, `MapLayer.cs`, `VisionPagesTests.cs` | AC-8 | T-1 |
| T-3 | UI player | D-14 journal | `app.css` | - | AC-5 | - |
| T-4 | UI forms | D-8 to D-13: compact fields, Run, Start series, pace | `Features/EpisodeForms/*`, `Features/Sandbox/Run/RunPage.razor`, `Features/Series/Start/*`, `Player/PlayerPace.cs`, `PlayerControls.razor`, `PaceFields.razor` (new), `app.css` | the official MudBlazor pages of text fields, selects and forms | AC-1 to AC-4 | T-2 (same files) |
| T-5 | UI statistics | D-15 | `Features/Statistics/Comparison.cs` | - | AC-6 | - |
| T-6 | UI training | D-16, D-17 | `Features/Training/**` | `StartTrainingPageTests.cs`, `TrainingFormTests.cs` | AC-10 to AC-12 | - |
| T-7 | UI shell | D-18 | `Shell/UiTheme.cs` | - | AC-13 | - |
| T-8 | Docs (Architect) | the views may now be calculated for the steps before the asked one | `docs/architecture/overview.md`, `.claude/rules/simulation.md` | - | requirement 8 | - |

Delegation: first T-1 to T-3, then T-4 to T-7. Existing tests that look for a changed label or a text button are adapted to the full label, never deleted or weakened.

## Test tasks (tester)
| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit (Simulation) | AC-7 | the expected cells come from an independent union in the test; first read of any part; several readers while steps are added; counted views |
| TT-2 | unit (Host, HTTP) and integration (recording from the database) | AC-7, AC-8 | null only with radius -1; recordings of version 1 and 2 are read and their saved bodies stay the same |
| TT-3 | unit (bUnit) | AC-8 | forward, back, jump, 3,000 steps, failed read, overtaken jump, both switches |
| TT-4 | unit (bUnit) | AC-3 | |
| TT-5 | unit (bUnit, fake clock) | AC-4 | also: an error of the pace does not hinder *Run*; an error of the seed does not hinder *Save as preset* |
| TT-6 | unit (bUnit) | AC-6 | |
| TT-7 | unit (bUnit) | AC-10, AC-11, AC-12 | |

## One-off checks
| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-9 | tester, last step of the round | a temporary test class in `AiSandBox.Simulation.UnitTests`, Release, not committed: 100x100, radius 100, episodes of 10,000 steps with at least 2,000 different cells and of 100,000 steps; `FindStateAfter(last)` as the first read plus the mapping to the DTO and JSON; 5 fresh episodes each | all below 1 second. The estimate is 0.1 to 0.5 seconds, so no comparison of pairs is needed |
| OC-2 | AC-1 | Architect | Run at 1700 x 950, a preset and a model with names of 50 characters; positions of all fields before, with focus, with an error | two lines, nothing moves |
| OC-3 | AC-2 | Architect | Start series at 1700 x 950, four rows as in the criterion; then 1000 px | one line per row, no scrolling, everything has a tooltip when cut |
| OC-4 | AC-5 | Architect | player at 1700 and 2560 px | journal 23% to 27% |
| OC-5 | AC-13 | Architect | every page: computed colours of all elements, also hover and focus; contrast calculated | nothing violet, at least 4.5 to 1 |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-14 | Run, preset or 30x30, radius 5, brain GoRight; watch the episode, switch *Show explored* and *Show vision*; look at Run, Start series, New training | explored, visible and unknown cells can be told apart at a glance; the pages look good |

## Review focus (reviewer)
- `ExploredCells`: no lock shared with the writer, no value after the asked step in an answer, memory does not grow with the steps.
- The explored set in the browser after going back, jumps, dropped steps, step 0.
- The pace: no event loop between the two places, no leaked subscription, first step after the set time.
- What a form sends after an invalid value; that *Save as preset* depends only on the settings of the episode.
- Accessibility: names and reasons of locked fields.

## Risks
- Fixed heights under the fields depend on the CSS of MudBlazor 9.17. The browser checks show it.
- Specs 0015 and 0014 change the same forms next.
