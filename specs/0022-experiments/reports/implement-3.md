# 0022 implement-3: T-6, T-7

Done: T-6 (API client, start with key, error texts, addresses) and T-7 (list of experiments, column and link in Trainings and on the page of a training). Nothing is committed. No blockers.

**Until T-11 every link to an experiment** (list, Trainings, page of a training) opens an address without a page, so the UI shows *not found* there.

## Checks
| Check | Result |
|---|---|
| `full-tests.ps1 affected 4e9eab5... -Classes TrainingStorageTests` | exit code 0 on the first run: Simulation 1810, UI 1247, Host 638, Decision 104, Integrations.AI 75, Statistics 23, integration 16 (with `MigrationRunnerTests`, added by the script) |
| `engineering/check-references.ps1` | passed, table not changed |

Not looked at in a browser. Nothing was measured.

## For later sessions
**Client** (`IApiClient`; in `FakeApi` with the calls `experiments 0 20`, `experiment 7`, `start experiment <key>`, `stop experiment 7`, `delete experiment 7`):
`GetExperimentsAsync(skip, take)`, `GetExperimentAsync(id)`, `StartExperimentAsync(dto, key)`, `StopExperimentAsync(id)`, `DeleteExperimentAsync(id)`.

**Start with key (T-10)**
- `new ExperimentStart(dto)` and `CommandSender.StartExperimentAsync(start)`. Key, retries and the unknown result are the existing `RepeatableStart` and `CommandSender.StartAsync`; nothing is copied.
- The form keeps the object for *Try again* and makes a new one after a change, as `TrainingForm` does with `TrainingStart`. The sender cannot enforce this.
- Text for the message after an unknown result: `ErrorTexts.UnconfirmedExperimentStart`.

**Error data (T-10, T-11)**, in `ApiException`:
- `Variants` (`VariantInUseDto`): of `ExperimentInUse` all that are in use, of `ExperimentPartlyDeleted` the one that is left.
- `TakenExperimentName` (`Name`, `IsOfTraining`): of `ExperimentNameTaken`.
- `ErrorTexts.Get(exception)` names all of it; `Get(code)` has only the general text. Examples: `... Nothing was deleted. Exits v1 is used by: series 3, 5; preset Large. Mine is used by: training Next.` and `A training has the name Exits v2 already.`

**Labels (T-9, T-11)**, in `SettingTexts`, names as constants in `Api/VaryingSettings`:
- `GetVaryingLabel(setting)`: the full label of the field. A setting that is not known keeps its API name.
- `FindVarying(setting)`: the `SettingText` of the field, with its explanation. Null for the threshold, whose text needs the side and the options (`GetThreshold`).
- Threshold: the list shows `Threshold, %`, because its answer does not say who learns. The form goes on with `Threshold, % of found exits` or `of catches`.
- It is the full label, not the shortened one that some fields show (`Blocks, %` is `Block share, %` here). Labels contain commas, so several are joined with `; `.

**Texts and components**
- `ExperimentTexts.GetStatus(status)`: `Running, 2 of 3 ended, 1 failed, 1 deleted`, only worded from the counts of the API. Use it on the page too, so that list and page are equal.
- `ExperimentTexts.GetVaryingSettings(settings)`, `ExperimentLink` (`Exits, variant 2`).

**Addresses** in `Routes`: `Experiments`, `Experiment`, `GetExperiment(id)`, `LikeExperimentParameter`, `GetStartTrainingLikeExperiment(id)`, `GetTrainingCharts(ids)`. No page reads the last two yet: New training ignores `likeExperiment` until T-13, and Charts takes only one training until T-12.

## Choices and deviations
1. The four general texts from T-1 to T-3 fit the spec and are unchanged. New is what they name.
2. The column *Experiment* stands between *Success* and *Created*. The spec names no place.
3. The empty list says that New training starts an experiment with several variants. This is only true after T-9 and T-10.
4. Files that the plan does not name: `TakenExperimentName`, `VaryingSettings`, `ExperimentLink.razor`, `ExperimentList`, `ExperimentRow`. `ExperimentTexts` was planned for T-11; the list needs its first part now.
5. No component of MudBlazor is used in a new way, so there was no research.

## For the architect
- `.claude/rules/frontend.md` says that only the starts of a series and of a training are sent again. The start of an experiment is now a third one. I did not change the rule; it fits T-14.

## What my tests do not prove yet
- **Form**: that nothing can be edited while the result is unknown, and that a double click sends one request (AC-12), needs T-10. Tested is only the sender: lost answer, 503, then success with the same key and the same object.
- **Real answers**: the JSON of the errors in the tests is written by hand after `implement-2.md`. No test reads an answer of the real Host with this client.
- **Same state in list and page** (AC-19): the page does not exist yet. The list is tested with four examples of counts, not with all cases of AC-19.
- **Error state of the list**: tested with a refusal (500). 503 with the bar *unavailable* is only tested in the shared reader, not on this page.
- **Clicks on links inside a row**: that they do not also open the row follows the existing pattern and has no test.
- **Look**: long names, a narrow window and the keyboard are left for OC-2.

## Files
- `src/AiSandBox.UI.Web`, new: `Api/` (`ExperimentStart`, `TakenExperimentName`, `VaryingSettings`), `Features/Training/ExperimentLink.razor`, `Features/Training/Experiments/` (`ExperimentsPage.razor`, `ExperimentList`, `ExperimentRow`, `ExperimentTexts`). Changed: `ApiClient`, `ApiException`, `CommandSender`, `IApiClient`, `SettingTexts`, `TrainingTexts`, `TrainingsPage.razor`, `TrainingPage.razor`, `ErrorTexts`, `Routes`, `TopMenu.razor`.
- Tests, new: `ExperimentsPageTests`, `RoutesTests`. Changed: `FakeApi`, `ApiClientTests`, `CommandSenderTests`, `ErrorTextsTests`, `MainLayoutTests`, `SettingTextsTests`, `SettingsOfPagesTests`.
