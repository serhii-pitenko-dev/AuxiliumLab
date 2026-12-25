# Implementation 2: T-3, T-4, T-5 (part (a), persistence, formats, viewing, statistics, API)

## State
- `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors. `check-references.ps1`: no violations. Pending model changes of Simulation: none.
- Unit tests, project after project: 2,539 passed in 6 projects, 0 failed.
- **Not run**: the integration tests and the migration `Enemies` against a real database (no containers, as agreed). I read only its generated SQL, up and down. The integration tests were adapted by reading and only compiled, so the tester's run is the first real check of the migration, the mappings and the readers.
- Nothing committed.

## T-3 Simulation, Migrations
- Migration `20261225204249_Enemies`. New columns:

  | Table | Not null (value of existing rows) | Nullable |
  |---|---|---|
  | `series` | `enemy_brain` (4), `enemy_speed` (2), `enemy_vision_radius` (5) | `map_enemy_count` (0), `map_enemy_distance` (5), both null without a generated map; `ready_map_enemy_count` (0), null without a ready map |
  | `presets` | the same three, `map_enemy_count` (0), `map_enemy_distance` (5) | |
  | `episode_results` | `all_steps` (= `steps`) | `caught_by` |

  No column has a default, not even during the migration. `Down` drops the columns.
- D-15: the number of the catching enemy is `World.CaughtBy`, its place in the list of the actors. `Episode.End` puts it into `EpisodeResult.CaughtByNumber`; result, recording list, recording and live run only carry it.
- Live run: passes the enemies to the episode, keeps the settings after `EnemyRules.ToSaved`, and is saved with them. `SeriesRun` passes them too.
- Formats: recording 3, ready map 2. Earlier versions have their own table of kinds, so `enemy` in them is unreadable. New files `recording-v3.json`, `ready-map-v2.json`; the old ones are unchanged.
- Viewing: `ViewedEpisode.GetSteps(StepRange)`. New `ActorViews` goes through the steps and calculates a view only when it is asked for and its actor stands in another cell. Steps before a page cost only the positions. `ExploredCells` skips the steps of enemies.
- The start from a caught step is refused by the existing rule for ready maps (two actors in one cell), field `startFrom`.

## T-4 Statistics
- `Caught` is a way to lose; `losses` always has both entries: `TurnLimitReached`, `Caught`.
- *Same conditions* as D-16, over all series together. Addition: a deleted model has no id any more, so two deleted models are told apart by their last names. Without that, two series with different deleted models and different enemies would count as comparable.

## T-5 API
**Requests** (`POST /api/live-runs`, `/api/series`, `/api/presets`): new optional object, every member optional:
```json
"enemies": { "count": 0, "distance": 5, "speed": 2, "visionRadius": 5, "brain": "Chaser" }
```
- The values above are the defaults. `brain`: `Random` or `Chaser`, case ignored. Limits hold also with `count` 0.
- Error fields: `enemies.count`, `enemies.distance`, `enemies.speed`, `enemies.visionRadius`, `enemies.brain` (`ValidationFailed`). Too many steps in all: field `maxTurns`, code `InvalidEpisodeSetup`, from Simulation.
- With `startFrom` or `map`: `enemies.count` and `enemies.distance` must be omitted, also the value 0.
- `map.objects[].kind` accepts `enemy`; `recording.outcome` accepts `Caught` (without a path condition).

**Answers**
- Live run, series, preset: `"enemies": { "count", "distance", "speed", "visionRadius", "brain" }`, never null. For a series with a ready map `count` is that of the map and `distance` is null. With 0 enemies the rest are the defaults.
- Live run: `steps` (hero), new `allSteps`, new `caughtBy` (1, 2, ... or null).
- Recording summary (list and single recording): `episode, outcome, caughtBy, turns, steps, allSteps, blockedSteps, shortestPath, seed, saved`.
- Outcomes: `ExitReached`, `TurnLimitReached`, `Caught`. Map objects have the kind `enemy`.
- Each step of `/steps`, and `/state`: new `enemyView`, null without enemies:
```json
"enemyView": { "cells": [{ "y": 0, "from": 1, "to": 4 }], "seesWholeMap": false, "seesHero": true }
```
  `cells` is the union of the enemies, never null; with radius -1 it is empty and `seesWholeMap` is true. `visible` and `explored` are always those of the hero, also after a step of an enemy; `newlySeen` is then `[]`. With hero radius -1 these three stay null.

**Query of `/steps`** (live run and recording)

| Parameter | Meaning |
|---|---|
| `from` | from 1, default 1 |
| `before` | from 1; the last `take` steps before this number, ascending. Together with `from`: 400 on `before` |
| `take` | 1 to 100, default 100 |
| `actor` | only `hero` (case ignored); anything else 400. Counts for `take`; the steps keep their numbers |

`total` is always the number of all steps.

**Options** (`GET /api/options`): new `enemies: { count, distance, speed, visionRadius, brains, defaultBrain }`, the first four as `{ min, max, default }`; new `maxEpisodeSteps` (100000); `recording.outcomes` has `Caught`. `brains` stays that of the hero.

## Uses of `Steps`
- **Now all steps**: live run `allSteps` (progress and paging), log message of a stopped live run, step of a failure, `RecordingSummary.AllSteps`; in the UI the progress of `RecordingsPage` and `ShownLiveRun`, and which of two answers is older.
- **All steps already, unchanged**: `ViewedEpisode.Total`, numbers of steps, `startFrom.step` and its limit.
- **Hero, unchanged**: `EpisodeResult.Steps`, column `steps`, recording filter with its path, totals and all figures, training stages.
- **Changed meaning**: `LiveRun.Steps` was the number of all steps and is now that of the hero.

## Deviations and additions
- `AddedPreset` returns the saved settings instead of only the radius: the answer to a save must show the defaults when there are no enemies.
- The log message of a completed live run ends with `, {AllSteps} of all actors`. Two tests that compare this text were adapted.
- `before` also works without `actor=hero`.

## Tests
- New: `EnemyViewTests` (views against the independent `LinesOfSight`, pages from any step), `EnemySeriesTests`, `EnemiesApiTests`; additions in `RecordingFormatTests`, `SavedFormatTests`, `CompareSeriesTests`.
- The assertion of `EveryKindActionAndResultComesBack` covers every kind again.
- Existing tests were adapted to new members, versions, texts and the second loss. `Losses.Single()` became the entry of `TurnLimitReached`, because the list now has two.
- Integration: migration counts raised (`OldSeriesTests`, `MigrationRunnerTests`, `LargerMapsTests`), new columns in the SQL rows, checks of the values of old rows and of missing defaults, version 3 in `DiagonalMovementTests` and `VisionTests`.
- Left to the tester: a schema file of the version directly before this migration (0015) with series on ready maps (value of `ready_map_enemy_count`), `Down` on real data, `enemy` through the real database.
- AC-22 (speed of a large page) was not measured (OC-1).

## For T-6 and T-7
- `ShownLiveRun.CreateState` fills `Enemies` with a placeholder until the first answer; T-6 must take it from the form.
- `RecordingFields.HasPath` allows a path condition for `Caught`, which the API refuses.
- `SeriesTexts.GetOutcome` and the other texts of the UI for `Caught`, and the kind `enemy` on the map, are not done.
- Map objects have no enemy number: number n is the n-th enemy by ascending id.

## Open questions
None that block. The two questions of `implement-1.md` are untouched.
