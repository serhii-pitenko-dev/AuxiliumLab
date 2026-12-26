# Plan: 0019-statistics-charts

Spec: `spec.md` (approved 2026-12-26). Branch: `feature/0019-statistics-charts` from `main`, which holds 0014; merged dependencies: none.

The spec was written while 0014 changed; it was compared with the finished code of 0014 on 2026-12-26: nothing differs. A series keeps the id of a deleted model, so requirement 18 (same model = same id) works as written.

The work has two parts: (a) T-1 to T-4: points, contract, saving, API; (b) T-5 to T-8: the page. Each part gets its pass of the tester; the two passes together are test round 1.

## Decisions
### Points (part a)
- D-1. **One recorder per training**, a plain class of `Domain` (`PointRecorder`): gets every ended episode, every learning and the start of a stage, and decides alone when a point is made (requirement 1). It knows neither the clock nor the database: the run gives it the running time at the cut. Numbers and places go on over the stages; the counts since the last point are reset at a cut and at the start of a stage.
- D-2. **Cut** (requirement 1): in `TrainingRun` after the answer of the trainer to a message, before the next actions are played; at the end of a stage after `FinishStageAsync` of the trainer. The rule: a learning in this message and at least ceil(episodes of the setting of the stage / 100) ended episodes since the point before; at the end of the stage: an episode or a learning since then. Episodes that ended in this message are in, because the games add them before the message goes out.
- D-3. **Rewards of an episode** (requirement 2) are added up in `TrainingGames`, per game and learning side, from the values that go into `CompletedDecision`, in `double`, and handed over when the episode ends. So a decision that the trainer drops counts too, and an episode that lasts over a point counts whole in the later one. The sum of the enemies is divided by the number of enemies placed in this episode; without a placed enemy the episode is not in the sum and number of the enemies. An actor that never decided adds 0 and is counted.
- D-4. **Contract**: the message `Learnings` (per side, in `Actions` and `StageModels`) gets an optional message `Learned` that is set exactly when this side has learned with this message: `decisions` (int32, the real rollout), `optional double randomness`, `optional double prediction`. A side learns at most once per message. The trainer calculates: randomness = -`train/entropy_loss` / ln 9, prediction = `train/explained_variance`, both read from the logger of this learner right after `train()`; the values of the logger are cleared before `train()`, so an old value can never be sent. A value that is not finite is not sent. In `Contracts/`: `LearningFigures(int Decisions, double? Randomness, double? Prediction)`, in `TrainerActions` and `TrainerModels` as a dictionary of the sides that have learned with this message.
- D-5. **Checks of Integrations.AI**: `Learned` is there exactly when the count has risen by 1, at least 1 decision, given values finite; otherwise `TrainerFailedException`, as for every answer that does not fit. No limits for the values themselves.
- D-6. **Weighted mean** of a point: sum of value x decisions / sum of the decisions of the learnings that have this value; none: null. Kept as sums in the recorder, saved as the mean.
- D-7. **Saving** (requirement 5): points that were made wait in the run and go into the next save: with enemies that is the one right after the learning, without enemies the one before the next learning, and always the one that finishes the stage, in the same transaction. They leave the list only after a save that has succeeded. Failing saves the ones that wait together with the failure; episodes since the last cut are dropped. A save whose outcome is unknown is a lost database, which ends the run, so nothing is sent twice. Points are only ever inserted.
- D-8. **Running time** of a point: what is shown on the page of the training at that moment: the sum of all saved times plus the time since the last save. `TrainingRun` keeps the sum.
- D-9. **Table** `simulation.training_points`, key (`training_id`, `number`), foreign key to `trainings` with cascade, so that cancel deletes them. Columns: `stage`, `running_ms`, `total_episodes`, `total_steps` (bigint: the place); `episodes`, `exits`, `catches`, `turn_limits`, `steps`; per side `*_reward_sum` (double), `*_reward_episodes`, `*_randomness`, `*_prediction` (nullable; all null for a side that does not learn). Entity `TrainingPoint` in `Domain`, not part of the aggregate `Training`: it is never changed, and loading a training must not load its points. Added through the unit of work.
- D-10. **Reading**: query `IGetTrainingPoints(id, after)` with its read port (ADR 0004): 404 for an unknown training, otherwise the points in their order, no pages (at most about 1,010). The list of trainings gets the number of points by a subquery.

### API and Statistics (part a)
- D-11. `GET /api/trainings/{id}/points?after=0` answers a list of `TrainingPointDto`; per learning side an entry in `sides` with reward sum, episodes, randomness and prediction (null: no value). No figures are calculated in Host: shares and averages are made by the UI from the counts (requirement 13). A negative `after` is 400.
- D-12. `StatisticsLimits.MaxSeries` becomes 30. The comparison of the UI keeps its own 10 (`FiguresTable.MaxCompared`).
- D-13. `SeriesComparison` gets the groups of series with an equal ready map (list of lists of ids; every ready map is in exactly one group, also alone; one that cannot be read is alone). Made with the same comparison as *same conditions*, once: `SameConditions` uses it too.

### Page (part b)
- D-14. Folder `Features/Statistics/Charts/`. As in the player: plain classes calculate, components draw. Route `/charts` with `?training=<id>` or `?series=<id>&series=<id>`: what was added first comes from the address (requirement 8), later changes stay on the page.
- D-15. **Drawing**: own SVG (decided in the spec), no JavaScript, no package. The size comes from the resize observer of MudBlazor, as in `MapPointer`; one unit of the drawing is one pixel. `ChartScale` (range, ticks, value to position) is one class for all axes and is tested by numbers. Every line is a component of its own that is drawn again only when its points, scale or colour change; the pointer and the tooltip are a layer above, so moving the mouse redraws no line.
- D-16. **Values** in one table (`TrainingValues`): name, whose value it is (training or side), calculation from a point, format, range. Horizontal ones the same way. The chart knows only positions and texts.
- D-17. **Colours**, given in this order, the first free one: `#257de0`, `#f47230`, `#00b894`, `#f2a600`, `#ee7fac`, `#008a17`, `#6a4ce2`, `#ec4647`, `#0092b3`, `#9c4a00` (checked by calculation for neighbours, also for colour-blind people). A training keeps its colour until its last line is removed. Its hero line is drawn full, its enemy line in the same colour dashed. Pairs of brains: the same 10; the 11th to 20th with a diagonal hatching, the 21st to 30th with a crossed one. Text is never coloured: the legend has the mark beside the text. Lines 2 px, grid light and thin.
- D-18. **Tooltip**: nearest drawn point to the pointer in x and y; all lines with a point in the same place (within 1 pixel) are named. It stays inside of the chart.
- D-19. **Reading** (requirement 9): one poller. A round reads for every training that was not ended yet first its state, then its points after the last known number; so when the state says ended, the points read after it are complete, and it is not read again. The object of a training on the page is new after every adding; an answer is only taken by the object that asked, so a late one brings nothing back. *Refresh* reads everything again from the first number for trainings and the figures of the series. 404: the training goes, with one message; a series that is gone is found as in `Comparison`.
- D-20. **Dialog** *Add trainings*: the paged list of trainings with the number of points and the reason when one cannot be added; *Add series*: the paged list of completed series with ticks. Both show how many can still be added.
- D-21. **Fairness** (requirement 21) in one class (`RunDifferences`) that returns sentences for the drawn series, the axis and the groups of equal ready maps; the figures come from `SeriesFiguresDto`, nothing is asked again.
- D-22. Names only as text of Razor, never as `MarkupString`; long names are shortened in the middle of the text by the program, not by CSS alone, so that the id after it stays visible.

## New packages, project references, migrations
- No package, no project reference.
- Migration `TrainingPoints` in Simulation: the new table only; nothing of the old tables changes.

## Feasibility checks
| Check | How | Result |
|---|---|---|
| The two figures can be read right after `train()` without `learn()` and its `dump` | In the image of 0014: a `Learner` with 328 decisions, three learnings, the last one with equal rewards | confirmed: `model.logger.name_to_value` has `train/entropy_loss` (-2.1965 at the start, 0.9997 after the division by ln 9) and `train/explained_variance`, new after every learning; `nan` with equal returns |
| Positions and speed of own SVG | Trial in the spec | confirmed there; WebAssembly by OC-2 |

## Integrations
| Integration | Protocol | Contract |
|---|---|---|
| Trainer (exists) | gRPC, ADR 0006 | `contracts/trainer.proto`, change of D-4. Host and trainer are updated together |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | contract, ml, Integrations.AI, Simulation `Contracts/` | D-4, D-5 | `trainer.proto`, `learner.py`, `training.py`, tests of `ml/`, `GrpcTrainerSession.cs`, `TrainerActions.cs`, `TrainerModels.cs`, scripted trainers in `tests/Shared` | these files | AC-3 to AC-5, AC-7 | - |
| T-2 | Simulation, Domain and Application | `PointRecorder`, `TrainingPoint`, rewards of the episodes (D-1, D-3, D-6) | `Domain/`, `TrainingGames.cs`, `TrainingGame.cs` | `StageOutcomes.cs`, `LearningActor.cs`, `TrainingReward.cs` | AC-1 to AC-3, AC-8 | T-1 |
| T-3 | Simulation, Application, Infrastructure, Migrations | Cuts, waiting points, saves, table, migration, query, number in the list (D-2, D-7 to D-10) | `TrainingRun.cs`, unit of work, `TrainingReader.cs`, `Queries/GetTrainingPoints/` | `SeriesDatabase.cs`, `TrainingStageMapping.cs` | AC-1, AC-6, AC-17 | T-2 |
| T-4 | Host, Api.Dtos, Statistics | D-11 to D-13 | `TrainingsController.cs`, DTOs, `SameConditions.cs`, `SeriesComparison.cs` | `CompareSeriesHandler.cs` | AC-5, AC-16 | T-3 |
| T-5 | UI | Drawing without a page: scales, line chart with marks of stages and tooltip, bar chart (D-15, D-18) | `Features/Statistics/Charts/` | `MapPointer.razor`, `MapGeometry.cs`, `MapLayer.cs` | AC-9, AC-14 | T-4 |
| T-6 | UI | Page *Charts* with *Trainings*: menu, adding, removing, values, axes, colours, polling (D-14, D-16, D-17, D-19, D-20, D-22) | same, `Routes.cs`, `TopMenu.razor`, `IApiClient.cs` | `PollingComponent.cs`, `Poller.cs`, `TrainingTable.cs` | AC-9 to AC-13, AC-18 | T-5 |
| T-7 | UI | *Runs*: groups, bars, pairs, warnings (D-17, D-20, D-21) | same | `Comparison.cs`, `FigureTexts.cs`, `SeriesTexts.cs` | AC-12, AC-14, AC-15, AC-18 | T-6 |
| T-8 | UI | *Show chart* on *Series figures* and on the page of a training, with the reason when disabled | `SeriesFiguresPage.razor`, `FiguresTable.cs`, `TrainingPage.razor` | these files | AC-16 | T-7 |

## Test tasks (tester)
Expected numbers are written in the tests or come from an independent record of the scripted episodes (spec).
| Id | Kind | Covers | Notes |
|---|---|---|---|
| TT-1 | unit | AC-1, AC-2, AC-3, AC-8 | recorder and run with the scripted trainer; `TrainingBySpec` of 0014 gets the points |
| TT-2 | trainer | AC-3, AC-4, AC-7 | values of the library taken by the test itself; weights and optimizer bit by bit with and without reading |
| TT-3 | integration | AC-5, AC-6, AC-17 | database lost before, during and after a save, commit without an answer, cancel during a save |
| TT-4 | unit, integration | AC-16 (API) | 30 and 31 series, groups of equal ready maps |
| TT-5 | unit, bUnit | AC-9 to AC-15, AC-16 (pages), AC-18 | positions in the drawing against a table by hand |

## What is not checked
How well a model learns (user decision, 2026-12-26; spec).

## One-off checks
| Id | Covers | Run by | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-19 | Architect | Host in Release with a database of its own and the trainer image of this branch: short trainings `Hero` and `BothInTurns`; sums of the points against the episodes of the stages; the page in the browser while one runs and after its end | sums equal, no error, the line grows |
| OC-2 | AC-20 | Architect, computer quiet, announced (about 2 minutes) | 10 trainings with 1,000 points each, written into that database by SQL; headless Edge at 1700x950: open the page with one training, add the others, 6 charts; time from the last click or the change of the axis until all lines are drawn, 5 times each after one warm-up | the slowest at most 3 s |
| OC-3 | build, rules | tester | `dotnet build`, `check-references.ps1`, `has-pending-model-changes` | clean |
| OC-4 | look | Architect | Every value and axis of both kinds once in the browser, long names, 10 lines | no error, readable |

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-21 | Open *Statistics*, *Charts* with own trainings and series | clear and readable |

## Review focus (reviewer)
- D-2, D-7: no episode and no learning lost or counted twice, over cuts, stages, failures and unknown outcomes.
- D-4: the figures are those of this learning and of this side; reading them changes nothing.
- D-19: late answers, removing and adding again, the last points of a training that has just ended.
- Requirement 13: calculated from counts; null is never shown as 0.
- Names as text (requirement 10). ADR 0004, 0005, 0006.

## Risks
- The page is the largest one so far. T-5 comes first, because the drawing is what no library helps with.
