# Implementation report 2: T-5 to T-8

T-5 to T-8 are done. Nothing is committed.

## Changed in part (a), which is being tested now

`GET /api/trainings/{id}` has a new field `points`, the number of saved points, after `runningSeconds`. The page of a training needs it to know whether *Show chart* can be pressed. The value was already read for the list, so no query changed: `TrainingProgress`, `SavedTraining.ToProgress`, `TrainingDto`, `TrainingMapping`. `TrainingsApiTests` is adapted (test data and the expected JSON). The property is `required`: a test of the tester that creates a `TrainingProgress` or a `TrainingDto` itself needs it.

## What was built

- **T-5, drawing** (`Features/Statistics/Charts/Drawing`, `Trainings/Line*`, `Runs/Bar*`). `ChartScale` (range, steps, value to position) and `ChartArea` (value to pixel) are used by both kinds. `LinePlotter` gives back the same objects for everything that has not changed, and the components compare only references. So a poll without new points and moving the mouse draw no line; bUnit tests check both.
- **T-6, Trainings.** One poller; a round reads all trainings that have not ended at the same time, each first its state, then its points. `ShownTraining` is a new object after every adding.
- **T-7, Runs.** Groups, bars, pairs (`BrainPair`), warnings (`RunDifferences`). The figures are read with the existing `Comparison`, which can now also have a single series.
- **T-8.** `ShowChartButton` on *Series figures* and on the page of a training; the reason is the tooltip of the disabled button.

## Choices the plan left open

- A training that cannot be read does not stop the others of its round: they are shown, then its failure is reported once.
- Removing a line of a training that has not ended begins a new round at once, so the others do not wait for its answer.
- Another address of the page is a new visit with the defaults. Trainings are still polled while *Runs* is shown.
- The horizontal axis ends at the last point of the shown trainings, also when that point has no value. So all charts of the page have the same one.
- An axis that fits the data ends at a line of the grid. A single value is in the middle.
- A percentage of 1,000,000% or more, up or down, is written with a power of 10 (`-1.23E+32%`).
- A value of the whole training is drawn like the first shown side: dashed when only the enemies are shown.
- The value over a bar is left out when the bars are too narrow; `0` and `—` are always there. Names of narrow groups are in up to three lines.
- Settings of the enemies are compared only between series with enemies; the number of enemies between all. A ready map has no share of blocks to compare.
- A series in the address that is not completed is taken out with a message. Of more than 30 series in the address the first 30 are shown.
- `Format` writes 0 instead of -0, because rewards and predictions are the first negative figures.

## Deviations

- D-15 says that the size comes from the observer "as in `MapPointer`". `ChartFrame` also listens to its event `OnResized`, as `MudTabs` of MudBlazor 9.17 does, because the drawing itself depends on the width.
- None otherwise. No package, no JavaScript, no change of the reference table.

## Checks

| Check | Result |
|---|---|
| Rebuild of the solution | 0 warnings, 0 errors in the last two full rebuilds. One before them reported 9 warnings whose text was not kept; they did not come back |
| Unit tests | all green: Decision 92, Host 522, Integrations.AI 72, Simulation 1,501, Statistics 21, UI.Web 810 |
| `engineering/check-references.ps1` | exit 0 |
| Look | The HTML of the page with invented data in headless Edge at 1000x1300: 4 lines with 2 charts, 30 bars with hatchings, tooltips, dialog |

New tests: `tests/AiSandBox.UI.Web.UnitTests/Features/Statistics/Charts` (95), with positions calculated by hand.

## Not checked

- The page was never opened in WebAssembly against a real Host: no real reads, no real resizing, no real mouse (OC-1, OC-4).
- Speed was not measured (OC-2).
- The integration tests were not run.
- Many lines in one place with long names in a narrow window can make a tooltip higher than the chart. It then goes over the edge instead of leaving names out.

## Open questions

None.
