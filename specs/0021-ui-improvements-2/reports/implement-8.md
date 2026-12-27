# Implementation 8: T-14, T-15, T-16

All three are done. Nothing is committed. T-17 and later are not started.

## Changed
**T-14, counting**
- `World.TryMove` returns what blocked a move (`MoveResult`). `Episode` asks before the hero's move whether it would enter the cell of an enemy that it sees. No random draw, reward or message was added or moved.
- An episode result has `WalkedIntoEnemy` and `EnemyStepsBlockedByEnemy`; `CollisionSums` adds them up for points, and a stage keeps them for its latest 1,000 episodes.
- Migration `20261227151508_Collisions`: 11 nullable columns without a default in `episode_results`, `training_stages` and `training_points`. It changes no row.

**T-15, figures**
- *Blocked steps*, *Walked into an enemy* and *In each other's way* in the table, panel, comparison, charts and the stages on the page of a training. Shares are always calculated from sums; a dash says why there is no number.
- An average over series counts only episodes that have the numbers (`EpisodesWithCollisions`), and the page says so when some do not.
- API: `blockedStepShare` of the figures of a series is replaced by `blockedSteps {count, of, value}`. New: `walkedIntoEnemy`, `enemiesInEachOthersWay`, `episodesWithCollisions`; `collisions` in a point; three shares in a stage.

**T-16, time left**
- `LearningPace` (Domain) keeps the window and gets all times from the run, which takes them from `TimeProvider`. `RunningTimeLeft` (singleton, memory only) holds the last value; `GetTraining` reads it. The run clears it at its end, and a value of another training or stage is never shown.
- `TrainingDto.TimeLeft` has the state, the seconds of stage and training (not rounded), episodes and learnings. `TimeLeftText` rounds and writes the line and its tooltip.

**Tests**
- New: `LearningPaceTests`, `TrainingTimeLeftTests` (whole run with the fake clock), `TimeLeftTextTests`.
- More in, among others, `EnemyEpisodeTests`, `PointRecorderTests`, `EnemyTrainingRulesTests`, `CompareSeriesTests`, `FigureTextsTests`, `ChartsChoiceTests`, `SeriesFiguresTests` (old and new episodes, AC-23), `TrainingPointsStorageTests` (sums in PostgreSQL), `TrainingPointsMigrationTests` (old rows are null, not 0).
- Changed expectations: one more migration in the counts; the new columns are left out where old rows are compared; `HeroThatEntersTheCellOfAnEnemyIsCaughtInTheMiddleOfItsTurn` now expects the new flag; `TrainingPageTests` has more columns.

## Run
| What | Result |
|---|---|
| Build of the solution (with the heavy project), `check-references.ps1` | no warnings, no violations |
| `Simulation.UnitTests` | 1572 passed |
| `UI.Web.UnitTests` | 986 passed |
| `Host.UnitTests` | 553 passed |
| `Decision.UnitTests` | 92 passed |
| `Integrations.AI.UnitTests` | 72 passed |
| `Statistics.UnitTests` | 23 passed |
| Integration: all named classes, and `TrainingPhasesMigrationTests`, `TrainingSidesMigrationTests`, `DatabaseTemplateTests`, `SeriesResultsTests`, `LargerMapsTests`, `EnemiesTests` | 117 passed |

- One test process at a time. After the runs of the other unit projects only numbers in `LearningPaceTests` were changed; Simulation and integration ran after that.
- `LeavingAsksWhileTheStartIsNotConfirmed(True)` and `RequestDuringThePauseEndsTheRun("shutdown", 4)` did not fail in any run.
- The stored reference episodes (`episodes-before-enemies.txt`, `old-model-episodes.txt`) are unchanged and their tests pass. A comparison of the input, rewards and messages of a scripted training with those of before (second part of AC-25) does not exist; the existing tests of rewards and messages pass.
- No migration was run on `aisandbox-postgres`; no container of others was touched.

**Not checked:** the program with Host and a browser, so also the layout of the wider tables and of the new line. No speed was measured: the plan asks for none in these tasks.

## Deviations and choices
- *Share of blocked steps* is now called *Blocked steps*.
- A training without the numbers of a chosen value stays in the legend and is named under the chart with the reason.
- The time left is also published when episodes end between two learnings, so that they are not missing any more during a long pause for learning.
- When the last stage finishes with a window that is not full, the line is only *Time left: finishing.*

## For the tester
- No run-level test has both sides learning in one answer. The run adds one learning per answer (`Learned.Count > 0`), so it counts once by construction, but only without enemies is it tested in a whole run.
- The heavy `PointsBySpec` leaves the collisions out of its comparison, so AC-17 and AC-18 have no independent calculation there yet.
- Glossary and overview documents are not changed (T-19).

## Open questions
None.
