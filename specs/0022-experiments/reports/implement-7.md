# 0022 implement-7: T-14

Done: T-14 (glossary, overview, tooltips, the sentence in `frontend.md`). Nothing is committed. No blockers; two points for the architect (below).

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests`, after the last edit of documents and code | exit code 0: Simulation 1810, UI 1415, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 16 (with `MigrationRunnerTests`, added by the script) |
| `engineering/check-references.ps1` | exit code 0, table not changed |

## Documents
- **Glossary**: *Experiment* and *Variant* were already there, since the approval of the spec, and agree with the code. Added: an experiment is deleted with its last training; what *Stop* and *Delete* of an experiment do (rows *Stop* and *Cancel*); the largest stage also gives an experiment its default name.
- **Overview**: table `experiments` and the contents of Simulation; flow *train a model* with the start of an experiment and a paragraph *Experiments*; the room for the enemies is also checked at the start of an experiment, after the look for its key; Charts shows up to 10 trainings; the principle about the queue.
- **`.claude/rules/frontend.md`**: the start of an experiment is the third one that is sent again. Nothing else in `.claude/` was changed.
- Searched without a change needed: the ADRs, `product-vision.md`, `CLAUDE.md`.

## Tooltips
| Field | Result |
|---|---|
| Number of variants, seed (all of requirement 7) | there, unchanged |
| Cells | there: the explanation of the common field and its limits; an existing test covers it |
| Common field that *varies* | there: its own explanation, and that the values are in the table |
| Switch | said that the user chooses the settings, but not where; now names *Add setting* |
| Name | **was wrong with the switch on**: it spoke of the name of the training. Now it is the name of the experiment, and the trainings and models get it with `v1`, `v2`... With the switch off the text is unchanged |

The button *Add setting* has no tooltip of its own: spec 0021 asks for them at settings, and its other buttons, such as *Propose stages*, have none either.

## Deviations
- The tooltip of *Name* is not in the list of the task (requirements 1 to 8); it belongs to requirement 10. Two assertions for it were added to an existing test, `SwitchShowsTheVariantsAndHidesThemAgain`.

## For the architect
1. `.claude/rules/simulation.md` says that locks are taken in the order "presets, then training". It is now presets, experiment, trainings by id. Not changed, because the task allows only the one sentence in `frontend.md`.
2. `.claude/rules/host-api.md` says that `TrainerNotAvailable` means a training was not started. It now also stands for an experiment. Not changed for the same reason.

## Not checked
- The new texts were not looked at in a browser (OC-2), nor was the diagram drawn.

## Files
- `docs/architecture/glossary.md`, `docs/architecture/overview.md`, `.claude/rules/frontend.md`
- `src/AiSandBox.UI.Web/Features/EpisodeForms/SettingTexts.cs`, `src/AiSandBox.UI.Web/Features/Training/Start/StartTrainingPage.razor`
- `tests/AiSandBox.UI.Web.UnitTests/Features/Training/TrainingVariantsPageTests.cs`
