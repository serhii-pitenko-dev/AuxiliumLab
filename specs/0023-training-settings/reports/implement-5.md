# Implement 5: T-13, T-14, T-15

Done: T-13, T-14, T-15 (part D in the UI, checkbox of the series). Nothing is committed. Only `src/AiSandBox.UI.Web`, its tests and this report changed.

## Tests

- `full-tests.ps1 affected 61cff9ba -Classes LiveRunTests,RecordingViewingTests`: exit 0. UI unit tests: 1205, all passed (1174 before). After that run only `app.css` changed (alignment of the numbers in the panel); the build and `check-references.ps1` passed again, the tests were not repeated for it.
- The first runs had failures. In the code I changed only the first drawing of `MapPointer` (one extra render). The others were old expectations (listed below) and mistakes in my new tests.
- No new package, project reference or migration.

**Not proven, to look at with OC-2 or by the tester**
- Nothing was tried in the running application. I only rendered a static page with the real style sheets in headless Edge, 288 px wide (the narrowest journal), light and dark: nine numbers, also several 100%, and the frame of the action can be read.
- Keyboard in the dropdown: it is the documented behaviour of `MudSelect`, no test. Ring and click on a real 150x100 map: only calculated positions are tested.
- Actors over the live source: the address of the request is tested, and the states of a running episode with a fake source. There is no page test of Run with enemies and a model (AC-26 "over both sources").

## What was done

**T-13**
- `PlayerView.ChosenActor` (`ActorChoice`: hero, enemy by number, all) replaces `IsJournalOfHero`; the switch *Only the hero* is gone. `EpisodePlayerView` sets the hero for every new player.
- `ActorField.razor` (dropdown) and a click on the map call the same method. The click uses the position of the release of the pointer: that of the click itself has only whole pixels, and a cell of a 150x100 map has about 4.
- `MapHighlight.razor`: a dark ring with a light inside, above the vision and below the actors.
- `HeroSteps` became `ActorSteps`, one per chosen actor. Choosing another one ends every wait at once. Lines and errors for a step that was left are dropped and read for the shown one.

**T-14**
- `NextMove`: looks in the steps that the player has, then one read `from=..&take=1&actor=<id>`. The answer stays valid until this step is shown, so playing reads at most once per move of the actor. An empty answer from before the end is asked for again.
- `ActorPanel.razor` has the numbers in the directions of the actions, with the number of the step, or the reason. Lines of the journal have a second row with the nine numbers and a frame around the action that was made. 0 is *<1%*; missing numbers are *No data*.

**T-15**
- *Record move probabilities* stands with the recording settings and is hidden without recording. It is sent with every series of a batch, copied by *Start similar*, and shown with the settings of a series when it is on.

## Decisions and deviations

- `EpisodePlayer` also keeps the choice, because journal and next move need it. `PlayerView.ChosenActor` stays the value of the page, as the plan says; one method sets both.
- For an actor without a trained model the journal lines have no second row. The reason is in the panel once, not in every line.
- Without enemies the one actor has the ring too: requirement 15 calls it the chosen one. Its name stays *Actor 1*, as in the journal today.
- The setting is a switch, like *Record episodes* next to it, not a box with a tick.
- A refused read of the next move is shown only in the panel and does not pause the player. It is tried again at another step (not while playing) or when the progress changes.
- The player has no keyboard shortcuts, so there was nothing to guard against the dropdown.
- `.map svg` has `overflow: visible`, so that the ring at the edge is not cut. This also shows actors at the edge of a large map completely.

## Third-party facts

- `MudSelect`, documented ([Select](https://mudblazor.com/components/select)): items with `MudSelectItem`; Space, Enter, arrows, Home, End and letters. Used that way, without additions.
- `MudVirtualize` 9.17.0, documented in the XML file of the package: `NoRecordsContent` is shown when there are no rows. Used for *has not moved yet*.
- `Virtualize` of Blazor, read in its source (`main`, not the exact version of the project): a cancelled read is only ignored when the exception has the token of the list. So the journal throws with this token.

## New tests

`NextMoveTests`, `ActorJournalTests`, `MoveSharesTests`, `ChosenActorPagesTests`; three in `MapViewTests` (ring, its size, click); one each in `RecordingFieldsTests` and `StartSeriesPageTests`.

## Existing tests that were adapted

| Test | Change | Reason |
|---|---|---|
| `HeroJournalTests` | `GetLinesAsync`, names of the calls, `All` chosen for the common journal | one method for the lines; the hero is the default |
| `JournalTests`, `EpisodePlayerRandomTests` | lines and total come as one page; `Journal.Count` is gone; lines are compared with the step shown at the end of the read | requirement 18, last point |
| `EnemyPagesTests` | dropdown instead of the switch; *All* chosen first | requirement 15 |
| `ApiClientTests` | `actor=7`, before and from | any actor, next step |
| `FakeApi`, `FakeEpisodeSource`, `ExploredPagesTests`, `DeleteInEveryListTests`, `TestEpisode`, `PageParts` | steps of any actor, models and probabilities, helper for the dropdown | changed interfaces, new tests |
| `RecordingFieldsTests`, `StartSeriesPageTests.EmptyMaximumSendsTheDefault` | `WithProbabilities = false` in the expected request | always sent |
| `FilledFormsTests` | the copied series has the setting on | proves the copy |
| `SettingsOfPagesTests` | one more setting | new setting |
| `SeriesTextsTests` | one more text | new setting |

## Files

- New in `Features/Sandbox/Player`: `ActorChoice.cs`, `ActorField.razor`, `ActorPanel.razor`, `ActorPanelTexts.cs`, `MapHighlight.razor`, `MoveShares.cs`, `NextMove.cs`; renamed: `ActorSteps.cs`.
- Changed there: `EpisodeMap`, `EpisodePlayer`, `EpisodePlayerView`, `IEpisodeSource`, `Journal`, `JournalList`, `JournalTexts`, `MapGeometry`, `MapPointer`, `MapView`, `PlayerMap`, `PlayerView`.
- Changed elsewhere: `ApiClient`, `IApiClient`, `LiveRunSource`, `RecordingSource`, `SettingTexts`, `SeriesTexts`, `RecordingFields`, `BatchSettings`, `app.css`. `SeriesCardLines` needed no change: it takes the text from `SeriesTexts`.

## Open questions

- None.
