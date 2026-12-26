# Implement 6: T-14, T-15, TD-2, TD-3

API and UI of trainings with enemies in which one side learns, models per side, and the two findings about the look of the player. Nothing is committed.

## Checks
- `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors.
- Unit tests, one project after another: 0 failed. Decision 92, Host 500, Integrations.AI 58, Simulation 1,430, Statistics 20, UI 700 (2,800; before 2,722).
- **Not run**: integration tests (they compile), Host, a browser, the real trainer. How the pages look is not seen by anyone yet; bUnit checks only what is in them.

## T-14: the shape of the API
**`POST /api/trainings`** (new, all optional): `learns` (`Hero`, `Enemies`), `brain`, `modelId`, `enemies` {`count`, `distance`, `speed`, `visionRadius`, `brain`, `modelId`}, `caughtPenalty`, `enemyRewards` {`catchReward`, `catchBonus`, `exitPenalty`, `penalty`}; per stage `withEnemies` (omitted: whether the training has enemies).
- What is omitted comes from `TrainingSettings.GetDefaults` and `ProposedStages`. An old request gives the same command as before (test).
- 400 with the own field: a value without meaning (also when it is the default), a mode that does not work yet, a mark that does not fit, a distance too large for a stage with enemies, too many steps. All is checked in Host, so it is 400 also with the trainer off.
- The opponent without a radius plays with that of its model (`UseRadiusOfModel`).

**`GET /api/trainings/proposed-stages`**: flat parameters `width`, `height`, `actorSpeed`, and new `learns`, `enemyCount`, `enemySpeed`, `enemyDistance`. Its errors have these names, not `enemies.distance`. Every stage has `withEnemies`.

**Answers**
- Training: `learns`, `sides` [{`side`, `learnings`, `hasUsableModel`, `seesEnemies`}], opponent with `modelName` and `modelDeleted`, `enemies`, all rewards (null: no meaning); stages with `withEnemies`, their own `thresholdPercent`, `caughtRate`, `turnLimitRate`. `hasUsableModel` of the training stays.
- List: `sides` as names. `GET /api/models`: `side`, `seesEnemies`; the same id can stand there once per side.
- `GET /api/options`: `training.modes`, for each mode its sides, whether stages without enemies are possible, episodes, and the defaults without and with enemies (null: the setting has no meaning). The UI takes from it which fields it shows. The joint modes need only more items here.
- Live runs, series, presets: `enemies.modelId`, with `modelName` and `modelDeleted` in answers. *Model in use* also has `trainingNames`.

In Simulation: `LearningModes.NeedsEnemies` (instead of two comparisons with `Hero`) and `TrainingSummary.Settings` (the list needs the side).

## T-15: the UI
- **New training**: *Who learns*, *Number of enemies*, line *Enemies* only above 0, opponent with brain or model of its side, rewards of the side that learns, threshold with the name of its success, column *With enemies* when the hero learns against enemies. What has no meaning is neither shown nor sent. With 0 enemies there are only the two new fields; the remark about the last rollout is there only then.
- **Stages follow the settings** as long as the rows are those of the last proposal: with enemies a change of mode, number, speeds or distance asks again; with 0 enemies speed and size change no row (0015). Changed rows are never replaced without the button. *Episodes per stage* of the user is kept.
- The default threshold (80 or 30) follows until the user changes it.
- **Page of a training**: mode, opponent with its model (also deleted), all rewards, exits, catches, turn limits and marks of the stages, learnings per side (requirements 19 and 20); links to Run and Start series with the side of the model. **List**: column *Success* (was *Found exits*): `71.0%`, for enemies `31.5% catches`.
- **Models**: lists per side, marks *training failed* and *does not see enemies*, locked radius per side in Run, Start series, presets and New training.

## Findings
- **TD-2**: a real space stands between position and *Seen by an enemy*, and the class that does not exist is replaced by `gap-x-4` (documented by MudBlazor and present in the css of 9.17.0).
- **TD-3**: *Show enemy vision* stands in the line of *Seen by an enemy*; state and rules are unchanged. That all buttons fit in one line at 1700 px follows from the switch being gone, but was not measured.

## Tests
- Host: every value of a request in the command (both modes) and in the answer; defaults; 29 wrong or meaningless requests; proposal inputs; models of enemies.
- UI: `TrainingWithEnemiesPageTests` (every value in the request, proposals, marks, thresholds, errors), pages of a training and the list, model lists per side.
- Existing tests were changed only where the shape changed: more fields in the JSON, constructors, test data. One expectation is reversed on purpose: `TrainedModel` for enemies is no wrong brain any more; without `modelId` the error is `enemies.modelId`.

## Own decisions, please check
1. The proposal has flat parameters (see above).
2. Run or Start series opened with a model of the enemies sets the number of enemies to 1 when it is 0; so does the mode `Enemies` in New training.
3. With 0 enemies a brain in `enemies` is no error, as in the other settings of episodes and in T-12; `caughtPenalty` is refused.
4. During an automatic proposal the table and *Start* are locked, the settings are not.
5. A failed automatic proposal is not repeated until a setting changes; the button asks again.

No deviation from the plan and no blocker.

## Rules that are wrong now
- `.claude/rules/host-api.md`, line 18: "`modelId` stands wherever a brain of the hero is given or answered". It now holds for the enemies too.

## To look at in the browser
- Player with enemies at 1700 px: buttons in one line, height of the map, the line with the switch.
- New training: 0 enemies (compare with 0010), Hero with enemies, Enemies; the line of settings with *Brain of the hero*; width of the table with the additional column.
- Typing in *Number of enemies* and going on with Tab: focus must stay while the stages are proposed.
- Page of a training with enemies; model lists with long names and marks.
