# Implementation round 5 (E): T-8, T-9

Result: T-8 and T-9 done. Nothing is committed. No new package, no migration. Host, a browser and Docker were not started: what the pages look like has not been seen by anybody yet.

| Check | Result |
|---|---|
| Build of the solution, `--no-incremental` | 0 warnings, 0 errors |
| `check-references.ps1` | exit code 0 |
| Unit tests | 2,166 green (Decision 40, Host 374, Integrations.AI 31, Simulation 1,214, Statistics 15, UI.Web 492, before 416) |
| Integration tests | not run: only the UI and the docs were changed |

## Done
**T-8**
- Menu *Training* with *New training* (`/trainings/start`) and *Trainings* (`/trainings`); the page of a training is `/trainings/{id}`.
- *New training*: the settings, the reward block, the table of the stages with its calculated values. Numbers of a stage stay when the largest map is made smaller and larger again. The trainer is asked every 5 seconds; while it is off, the command that starts it is shown. The start is repeated with its request key like the start of a series; when it stays unknown, the form is locked with *Try again* (same key and content) and *Give up*.
- *Trainings*: pages of 20, polled, a click opens the training.
- Page of a training: stages with bars and marks, reason, error, settings, learning parameters and versions, *Rename*, *Cancel*, and *Run* and *Start series* when the model can be chosen. It is read every 5 seconds until the training has ended or does not exist, then only after a command.
- The field *Brain* of Run and Start series offers the brains without `TrainedModel`, then the models. A model fills in and locks the vision radius. `?model=<id>` opens both forms with a model; it is chosen after the preset *Default*, whatever answer comes first.
- `ApiException` has `SeriesIds` and `PresetNames`; the message of `ModelInUse` names them.
- Waiting lines in Executions, Trainings and the page of a training; the name of the model, with *(deleted)*, wherever a brain is shown; the text of *Stop all*; *Save* of a live run.

**T-9**
- ADR 0006; ADR 0003 (four rows closed, training, exception for the text of the trainer); ADR 0002; `overview.md` (272 lines: flow of a training, section *The trainer*, ADR index); `glossary.md`; `CLAUDE.md` (38 lines).
- Rules `ml.md`, `integrations.md`, `decision.md`, `simulation.md`, `host-api.md`. Also `frontend.md` and `tests.md`, where one sentence each was no longer right.
- That `docker compose up` does not rebuild the image of the trainer, and `docker compose build trainer`, are in `overview.md`, `CLAUDE.md`, `ml.md`, `integrations.md` and ADR 0006. There is no README.

**Files:** `src/AiSandBox.UI.Web` (`Api`, `Shell`, `Features/Training` new, `Features/EpisodeForms`, `Features/Series`, `Features/Sandbox`, `Features/Statistics`, `wwwroot/css/app.css`), `tests/AiSandBox.UI.Web.UnitTests`, `docs`, `CLAUDE.md`, `.claude/rules`.

## Decisions and deviations
- **`TrainerNotAvailable` does not count as *server unavailable*** in `ApiException.IsUnavailable`, although it is 503. Otherwise the start would be sent four times over 7 seconds, and the user would wait for an answer that is already clear.
- **`Poller` has an optional `isFinal`**, because the page of a training stops polling by itself when the training has ended.
- `SavePresetDialog` is now `Shell/NameDialog`, used for presets and for *Rename*. `SeriesStart` and `TrainingStart` share `RepeatableStart`.
- The models are read once when a form opens, like the presets. A model that is finished while a form is open is offered after the page is opened again.
- *Name* of the form is empty and shows the name of Host without its number as placeholder and hint. A typed name is sent as it is.
- The stage in which a training failed is shown as *failed* (D-18).

## Known limits
- *Save* of a live run whose model is deleted: the API does not say whether the live run was saved before. The page knows it only from its own save. After the page is opened again, *Save* is disabled although Host would answer with the existing series.
- Found exits are rounded to one decimal, the threshold is not: with fewer than 1,000 episodes 79.98% is shown as *80.0%, not reached*.

## Open questions and blockers
- No blocker.
- For the Architect: `.claude/skills/architect/stages/plan.md`, line 13, still says that the ADR about the protocols does not exist. ADR 0006 has it now. The file is not in the plan, so it is unchanged.

## For the tester
- New tests: `Features/Training/TrainingFormTests`, `StartTrainingPageTests` (AC-20), `TrainingPageTests` and `TrainingsPageTests` (AC-21), `Features/EpisodeForms/ModelChoiceTests` (AC-21, forms). More in `ApiClientTests`, `CommandSenderTests`, `PollerTests`, `ErrorTextsTests`, `FormatTests`, `ExecutionsPageTests`, `RunPageTests`.
- Helpers: `PageParts` (fields, buttons, tables), `TestData.CreateTraining`, `CreateStage` and `Model`; `RenderPage` takes parameters of the page. `TestData.Options` lists `TrainedModel` now, so the existing tests of the brain field check that it is not offered alone.
- Not tested: the menu; leaving *New training* while a start is not confirmed; saving a preset with a model; *Duplicate* of a row with a model; a cancel of a training without an answer; the name with *(deleted)* in Series figures, the comparison and Recordings; the learning parameters and versions on the page; the list of trainings while the user leaves it.

## For the Architect, in the browser
Needs the database with the migration `Training` applied (`dotnet run --project src/AiSandBox.Migrations`).

| Page | Steps | What must be seen |
|---|---|---|
| Menu | open *Training* | between Series and Statistics: *New training*, *Trainings* |
| New training | trainer off | a warning with `docker compose up -d --wait`; *Start* is refused with a clear message and the command; after the start of the trainer the warning goes within some seconds |
| New training | largest map 50, change turns and speed, back to 20 | five and two rows, the table is readable at the usual window width, the calculated values follow, typed numbers stay |
| New training | speed 10 and 5,000 turns in a stage | the error under the turns, nothing is sent |
| New training | small stages (100 episodes), *Start* | the page of the training opens |
| Training, running | watch some rollouts | the row of the current map stands out, bar and numbers move without flicker, a stage with more episodes than its number has a full bar |
| Training, below the threshold | threshold 100, small stages | the mark at the stage, *Completed early, threshold not reached* |
| Training, queued | start a second one, and a series | *Waiting for training ...*, the number before it, also in Executions |
| Training | *Rename*, also to a name that is taken | the new name in the title; the error under the field |
| Training, failed | `docker compose stop trainer` while it runs | the error with code, time, stage, episodes and TraceId; then the hints of the first row again |
| Training, finished | *Run* and *Start series* | the model is chosen, the radius is locked, everything else is free |
| Run | play with the model, cancel its training meanwhile | the name with *(deleted)*, *Save* is disabled with the reason |
| Training | *Cancel* while a preset or a stopped series uses the model | the message names the series and the preset; the training stays |
| Executions | *Stop all* while a training runs | the dialog says that trainings go on, and it does |
