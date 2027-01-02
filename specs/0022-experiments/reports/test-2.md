# Test report 2

Short round: only the fixes of TD-1 to TD-3. One new defect, TD-4 (minor): the fix of TD-2 loses a wrong text in the seed field when the switch changes. All permanent tests pass. Code under test: 0446c5b; the two changed test files are not committed.

## Coverage
| Criterion | Method | Tests or check | Result |
|---|---|---|---|
| AC-26, TD-1 | one-off (OC-2) | focus beside the fixed column; bUnit cannot see it | for the Architect |
| Requirement 7, TD-2 | test | New `TrainingVariantsPageTests.SeedHasItsTextBesideItAndKeepsItsValue`: with the switch on, seed and text are in one group; off, the field is in no group and the text is gone; a typed number is kept in both directions and is sent | pass |
| TD-2, look | one-off (OC-2) | the text stands beside the field | for the Architect |
| TD-3, period | test | `ExperimentPageTests.PageShowsEverythingOfOneAnswer` (*..., 1 failed. * before the time left), `PageIsReadUntilTheLastVariantHasEnded` (without a time left exactly the state, no period); both got an assertion | pass |
| TD-3, trace and *Add setting* | one-off (OC-2) | CSS only | for the Architect |
| Requirement 1, common fields and the switch | test | a seed that is a number: pass. A text that is no number: TD-4 | **fail** |

The new test and the one for the period fail on the code before the fix (51cd05d, scratch clone), so they find what they are for. OC-1 and the other results of round 1 were not repeated.

## Run of the affected tests
- Base 64bb13b15c60b12d3f7feb127c7ab450532c6a07, commit 0446c5bdae0d4d72282d507c2f056656a617e1b2 plus the uncommitted `ExperimentPageTests.cs` and `TrainingVariantsPageTests.cs` in `tests/AiSandBox.UI.Web.UnitTests/Features/Training/`.
- `pwsh -NoProfile -File engineering/full-tests.ps1 affected 64bb13b -Classes TrainingStorageTests`
- Exit code 0. No test was changed after it.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| UI.Web.UnitTests | 1433 | 0 | 0 |
| Host.UnitTests | 638 | 0 | 0 |
| IntegrationTests (`TrainingStorageTests`) | 10 | 0 | 0 |

## Open findings from earlier rounds
| Id | Result |
|---|---|
| TD-1 | not checked by me, for the Architect |
| TD-2 | grouping fixed (test); look for the Architect; the fix causes TD-4 |
| TD-3 | period fixed (test); trace and *Add setting* for the Architect |

## New defects
### TD-4, minor, production code, requirement 1
A text in *Seed* that is no valid number disappears when *Several variants* is switched, and the start is then no longer refused.

- Steps: New training, type `abc` in *Seed* (*Not a valid number*, *Start* sends nothing). Switch *Several variants* on, add a setting, *Start 2 trainings*.
- Expected: as before the fix, `abc` and its error stay and nothing is sent.
- Actual: the field is empty, without an error, and the experiment is sent without a seed, so Host draws one.
- The same with 20 digits, with a valid number typed before the wrong text (that number does not come back), and from on to off: an ordinary training is then sent without a seed.
- Regression of the TD-2 fix: the same steps on 51cd05d keep the text and send nothing.
- Cause: `StartTrainingPage.razor` renders `@seed` in two branches of `@if (form.Variants.IsOn)`, one inside a `div`. Blazor makes a new `SeedField` at the change; the value is in the form, the wrong text only in the old component.
- Why minor: no acceptance criterion names this case, a valid seed is kept, and the emptied field can be seen before the start.

This test fails on 0446c5b and passes on 51cd05d (run in the clone). It is not in `tests/`, because the affected tests have to be green; it can go into `TrainingVariantsPageTests` with the fix:

```csharp
    /// <summary>Requirement 1: a seed that is no number is still there, and refused, after the switch.</summary>
    [TestMethod]
    public async Task WrongSeedStaysAfterTheSwitch()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.SetAsync("Seed", "abc");

        await SwitchAsync(page, true);
        await AddAsync(page, Exit);
        page.Click("Start 2 trainings");
        await context.AdvanceAsync(page, 1);

        Assert.AreEqual("abc", page.GetValue("Seed"));
        Assert.IsEmpty(sent);
    }
```

`SeedHasItsTextBesideItAndKeepsItsValue` also asserts that the field is in no `.row-group` with the switch off; a fix has to keep that.

## Environment problems
None.

## Manual checks for the user
Unchanged: AC-28, steps in `test-1.md`.

## OC-2 repeated (Architect, browser, 0446c5b)
| Finding | Observed | Result |
|---|---|---|
| TD-1 | form, 1280 px: Shift+Tab from variant 10 to 2: the cell begins at x 393, the fixed column ends at 233. Experiment page, 600 px: Shift+Tab from the last to the second header: 233 beside 217 | fixed |
| TD-2 | seed and text stand together on one line after the wrap | fixed |
| TD-3 | no trace in the screenshots at 100%; *Ended, 10 of 10 ended* without a period. With a time left only the unit test was run. *Add setting*: measured by the implementer only | fixed |
