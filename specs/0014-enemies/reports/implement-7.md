# Implementation 7: T-16, `BothInTurns`

T-16 is done in all layers. Build: 0 warnings, 0 errors. `BothAtOnce` is still refused (400 at `learns`). Nothing is committed.

**Not checked:** Host and the real trainer together in this mode (each side is tested alone, Host with the scripted trainer), the pages in a browser, and `Down` of the new migration.

## Per layer
- **Trainer** (`ml/trainer/training.py`, `learner.py`): `Phases` counts the learnings of the side whose turn it is and changes the sides. There is one for the whole training, so the count goes on over the end of a stage. The message has not changed; in `contracts/trainer.proto` only a comment has.
- **Integrations.AI**: no change; it already sent the number and refused a missing, doubled or unknown side.
- **Simulation**: `LearningsPerPhase` (1 to 100, default 3, only in this mode), stage state `Finished = 5`, no threshold and no early end. The trainer is asked for both sides, Host's brains play nobody. Both models are saved in the one save of the stage. Proposal and default name needed no new code.
- **Database**: new migration `20261226125548_TrainingPhases` with the nullable column `learnings_per_phase`.
- **API**: mode `BothInTurns`; `learningsPerPhase` in the start, the defaults of a mode, the answer of a training and the options (limits, default).
- **UI**: New training has the mode, *Learnings per phase*, rewards of both sides, no opponent, no threshold. The page of a training shows both sides, their learnings, *finished*, and Run / Start series for each side with a model. Column *Success*: `59.0% exits, 31.5% catches`.

## Requirement 18, change of sides
| Sentence | How |
|---|---|
| Only the decisions of the side that learns are kept | A side that waits still chooses with its weights, always drawn from the probabilities. Its decision is only remembered as "pending, not kept" and disappears when it completes. |
| Pending ones of the old side are dropped | `Learner.wait()` at the change turns them into "not kept" and drops completed ones. They are not used when they complete, also not in the next phase of this side. |
| (follows from both) | A decision made while waiting that completes in the side's own phase is not kept either. |
| The hero begins, the sides change after N learnings | The change comes directly after the learning, before the next actions are chosen. The new side has 0 decisions then, so it cannot learn from the same message. |
| End of a stage | Only the side whose turn it is learns once more, from at least 256 decisions; fewer are dropped. This learning counts for the phase and can end it. |
| The waiting side stays unchanged | Tested bit by bit: weights and optimizer. |

## Deviations and decisions
1. **A new migration instead of a longer `TrainingSides`.** The plan names `TrainingPhases` for (c), and your database `aisandbox-oc14` probably has `TrainingSides` already. That database needs the new migration. `Fixtures/schema-0014-enemies.sql` is the schema before `TrainingSides` and stays as it is.
2. **`Down` deletes the trainings with `learns = 3`** with their stages and models: the version before cannot play them and does not know the state 5.
3. **Host now checks every model it gets** (D-18), also that of a side that has not learned yet. Such a model is not saved, but a damaged one fails the training. This also holds for trainings in which one side learns.

## Tests
| | Result |
|---|---|
| Unit tests: Decision, Host, Integrations.AI, Simulation, Statistics, UI | 92, 513, 62, 1466, 20, 708, all passed |
| `ml/tests` in `aisandbox-trainer:0014` | 33 passed |
| Integration, by class: the four you named, `MigrationRunnerTests`, `OldSeriesTests`, `EnemiesMigrationTests`, `LargerMapsTests`, `TrainingStorageTests`, `TrainedModelTests` | 69 passed |
| `check-references.ps1`, `has-pending-model-changes` | clean |

- New: phases, own decisions and the waiting side (`ml/tests/test_sides.py`, `test_service.py`); rules, runs and damaged models (Simulation); settings, errors and answer (Host); form, page and list (UI); `ModelsOfBothSidesInTurnsAreThoseOfOneStage` (integration: right, missing, twice, damaged, each read again after a restart).
- Existing tests changed only where the behavior changed on purpose: `BothInTurns` is no longer refused (Host rules, trainer), the JSON has the new field, there is one more migration and column.
- The first build of the image failed with a Docker error about a missing snapshot; the same command then worked.

## Open questions
None that block. `.claude/rules/host-api.md`, line 18, was already out of date before this task; I did not touch it.

## Left for T-17
- Add `BothAtOnce` to `LearningModes.Available`. `LearningsPerPhase` is null there and 0 is sent; the trainer then lets both sides learn at the same time, which it already accepts.
- Its migration, if it gets one: `Down` has to treat `learns = 4` too. Without one, `Down` of `TrainingPhases` must.
- Tests of the mode in all layers, its entry in `OptionsApiTests`, and the mode in the UI test data. The texts about turns appear only when `LearningsPerPhase` is set.

## To look at in the browser
1. New training, *who learns*: `BothInTurns`. The row with *Learnings per phase*, the rewards under *Hero* and *Enemies*, the columns with two values (`800 / 400`) at narrow widths.
2. Change the mode there and back: the threshold returns, the opponent fields too.
3. A short joint training with the real trainer: learnings of both sides, *finished*, four buttons in the header (do they fit in one line?).
4. A training with so few learnings that the enemies never learn: only the hero's buttons and only the hero's model.
5. List of trainings, column *Success*; the model lists of both sides in Run and Start series.
