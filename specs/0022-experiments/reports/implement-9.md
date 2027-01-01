# 0022 implement-9: TD-4

Done: TD-4. Nothing is committed. No blockers, no open questions.

- `src/AiSandBox.UI.Web/Features/Training/Start/StartTrainingPage.razor`: one `SeedField`, always in the same `div`. Its class is `row-group` with *Several variants* on and `d-contents` with it off (the class of MudBlazor 9.17.0 for `display: contents`, so no CSS of our own). The component stays the same, and a wrong text with it.
- `tests/AiSandBox.UI.Web.UnitTests/Features/Training/TrainingVariantsPageTests.cs`: `WrongSeedStaysAfterTheSwitch` from `test-2.md`.
- This settles the point about a lost wrong text in `implement-8.md`.

Checks: build of the solution without warnings or errors; UI unit tests, 1434 passed, 0 failed, with `SeedHasItsTextBesideItAndKeepsItsValue` and the new test. As told, no integration tests.

Not checked in a browser: the look of the row with the switch off. There is now a `div` around the field there, but with `display: contents` it has no box of its own, and no rule in `app.css` depends on the field being a direct child of the row.
