# Test round 3: time per episode in milliseconds (T-23)

Tested: commit `570a42c`. Scope: the last bullet of requirement 43 (AC-56). The rest of the feature: `test-2.md`.

**Result: AC-56 passes. No defect found.** No test was added or changed.

## Coverage

| Criterion | Method | Tests | Result |
|---|---|---|---|
| AC-56, how the value is shown | test | `FormatTests.ShortDurationHasThreeDigits`, `SeriesFiguresPageTests.AverageTimePerEpisodeHasItsThreads`, `TrainingPageTests` (column and settings) | pass |

## Own calculation
A program in the scratchpad compiles the real `Format.cs` and compares it with a calculation of its own in whole numbers, from the exact value of the `double`. 939,992 values, 0 different: 2,000 neighbours on each side of every border, exact halves of the third digit, random values from 0.0001 ms to 100 s, and random times divided by episodes.

| Border | Just below | At the border |
|---|---|---|
| 0.001 ms | 0.000999 ms: `less than 0.001 ms` | `0.00100 ms` |
| 1 ms | 0.9994 ms: `0.999 ms`; 0.9996 ms: `1.00 ms` | `1.00 ms` |
| 10 ms | 9.994 ms: `9.99 ms`; 9.996 ms: `10.0 ms` | `10.0 ms` |
| 100 ms | 99.94 ms: `99.9 ms`; 99.96 ms: `100 ms` | `100 ms` |
| 1 s | 999.4 ms: `999 ms`; 999.5 ms: `1.00 s` | `1.00 s` |
| 10 s | 9.994 s: `9.99 s`; 9.996 s: `10.0 s` | `10.0 s` |
| 1 minute | 59.94 s: `59.9 s`; 59.95 s: `1 min 0 s` | `1 min 0 s` |

The spec does not say which unit a value gets that is only rounded up to 1 s or 1 minute. The code takes the unit of the rounded value; that does not contradict the spec.

`FormatTests` has cases on both sides of every border, so nothing had to be added.

## Where it is used
Found by reading the code; the tests named above prove the texts.
- Column of the stages (`StageProgress.razor`), settings of a training (`TrainingTexts.cs`) and *Series figures* (`FiguresPanel.razor`) all go through `EpisodeTimeTexts.Get` to `Format.ShortDuration`. Nothing else calls it.
- A search in `src`, `tests`, `docs` and the spec and plan of 0021 found no text or expectation of this value in seconds below 1 second. What is left with such seconds is the time axis of the charts (`ChartTexts`, `ChartScaleTests`), which does not show this value, and SQL test data.

## Run of the affected tests
- Base `3f394fa`, HEAD `570a42c`, no changed test files.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 3f394fa`
- **Exit code 0**, of the script and of both projects. No integration project started.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| UI.Web.UnitTests | 1,123 | 0 | 0 |
| Host.UnitTests | 553 | 0 | 0 |
| **Together** | **1,676** | **0** | **0** |

## Open findings of earlier rounds
None open in `state.md`.

## New defects
None.

## Environment problems
None.

## Manual checks for the user
None. The new texts were not looked at in a browser in this round.

# Addition: stronger tests for RV-2 and RV-3

Findings of `review-2.md`. HEAD `89cb4bb`, two changed test files, not committed. No production code changed.

**Result: both findings are fixed. The stronger tests pass with the present code, so they found no defect.**

| Finding | Criterion | Test | What it checks now | Result |
|---|---|---|---|---|
| RV-2 | AC-3 | `DeleteSelectedTests.DialogNamesTenAndEveryUnfinishedOne` | the whole list in the dialog, in order: Training 12 to Training 3, then *and 2 more*; both unfinished rows by name and state: Training 7 (among the ten) and Training 1 (not among them) | fixed, pass |
| RV-2 | AC-3 | `DeleteSelectedTests.ConfirmedRowsAreSentOnceNewestFirst` | while the dialog is open, Training 2 disappears and Training 4 is added; the page has read the list again (2 selected); still 3, 2 and 1 are sent, once each | fixed, pass |
| RV-3 | AC-31 | `EnemyAmountTests.ProposalLowersTheTurnsOfAStageByItsOwnNumber` | the turns of all four stages; the comment is corrected | fixed, pass |

## Turns calculated by hand
From the specs (0013 to 0015 and 0021, requirement 23), before the test ran. Map 30x30, 5.44% of the cells, speed of the hero 3, of the enemies 10. Turns: 20 x side, at most 20,000 / 3 = 6,666, at most 100,000 / steps in a turn.

| Stage | Enemies | Steps in a turn | 20 x side | 100,000 / steps | Turns |
|---|---|---|---|---|---|
| 10x10, without enemies | 0 | 3 | 200 | 33,333 | 200 |
| 10x10 | 5 | 53 | 200 | 1,886 | 200 |
| 20x20 | 22 | 223 | 400 | 448 | 400 |
| 30x30 | 49 | 493 | 600 | 202 | 202 |

The same as the numbers of the reviewer.

## Planted errors
Only in a new clone in the scratchpad (`rv23-clone`), one at a time, each with the old and the new version of the test. Without an error both versions pass.

| Planted error | Old test | New test |
|---|---|---|
| Dialog lists the ten oldest names instead of the newest | passes | fails: list of names |
| Unfinished rows are named only when they are not among the ten | passes | fails: Training 7 is missing |
| Rows are read again from the ticks after the dialog | passes | fails: not 3 deleted |
| Turns of every stage are limited with the number of the largest map | passes | fails: 200, 200, 202, 202 |
| Stage without enemies gets 40 turns for each cell | passes | fails: 400, 200, 400, 202 |

## Run of the affected tests
- Base `570a42c`, HEAD `89cb4bb` with the two changed files `DeleteSelectedTests.cs` and `EnemyAmountTests.cs`.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 570a42c`
- **Exit code 0**, of the script and of both projects. No integration project started.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Simulation.UnitTests | 1,606 | 0 | 0 |
| UI.Web.UnitTests | 1,123 | 0 | 0 |
| **Together** | **2,729** | **0** | **0** |

New defects: none. Environment problems: none. Manual checks: none.
