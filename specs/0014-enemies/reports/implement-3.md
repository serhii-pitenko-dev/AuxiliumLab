# Implementation 3: T-6, T-7, T-8 (part (a), UI and rules)

## State
- `dotnet build AiSandBox.slnx`: 0 warnings, 0 errors. `check-references.ps1`: no violations.
- Unit tests, project after project: 2,573 passed in 6 projects, 0 failed (UI 667, before 633).
- **One part of requirement 27 is not done: ready maps in the forms.** See Blocker.
- Not run: integration tests (only the UI, its tests and the rules changed), Host, a browser. Look, widths, contrast and speed are not checked, only calculated or tested with bUnit.
- The API is not changed. Nothing committed.

## Blocker: ready maps in the forms
Requirement 27 and AC-21 want the number of enemies shown and locked with a map from JSON or from a recording, and the fields back after a change to a generated map. The UI has no way to choose a ready map: spec 0005 puts it out of scope ("the API of 0008 stays, the UI does not offer it"), and no later spec adds it. No form can get into this state, so I built nothing for it: a choice of the map source is a feature of its own (where to choose, how to give JSON, what becomes of width, height and blocks).

What exists: a series started through the API on such a map shows the number of its map without a distance (card, figures).

**Decision needed from the user:** drop this sentence and its part of AC-21, or add the choice of a map to the UI, here or in a spec of its own.

## T-6 Forms and texts
- *Enemies* is the last of the numbers in Run and Start series. Above 0 a line *Enemies* follows with distance, speed, radius and brain. With 0 the request has no `enemies`; hidden fields are neither checked nor sent, and keep their text.
- To keep one line per row in Start series, preset and brain are 14rem (15 before), width, height, blocks and speed 4.5rem (5 before). Calculated from the 1625 px measured in 0010: about 14 px are left at 1700 px, with a seed per row.
- The sum of steps is checked in the form too, at *Maximum turns*: *At most 970: all actors together can make 100,000 steps.* It is checked again when a speed or the number changes.
- Presets fill and save both sides. The live run gets its enemies from the form.
- *Caught* in all texts, lists and figures. The path condition is locked with every lost outcome.
- Lists show both brains: `GoRight against 3 x Chaser`.
- *Steps*: where hero and all actors differ, the text says both (`1 step of the hero, 3 of all actors`): end of the player, recording line and list. Progress of a live run: `of all actors`. Recording filter: hint `of the hero`. Statistics: a note when a shown series has enemies.

## T-7 Map and player
- Enemies are red **squares** with their number, the hero stays a blue circle with its id. In one cell the corners of the square are seen behind the circle.
- Layers: grey, grid, blocks and exit, red area, blue area, enemies, hero, trail. Each area is one element. The tint of the enemies is a brighter red than the enemies, so that the mix with blue differs from the grey.
- With enemies the trail and its marks have a white edge: orange on the mixed color would have had a contrast of about 1.25 to 1.
- *Show enemy vision* and *Seen by an enemy: yes / no* are there only with enemies on the map. The switch is disabled with radius -1.
- After a step, equal areas keep their object, so only what has changed is drawn again. A step of one enemy draws only the enemies again when the areas are the same (tested).
- Trail: only the steps of one actor in one turn. Position: `Step 12 of 534 (all actors) · Turn 4 · Enemy 2`.
- Journal: `Hero` or `Enemy 2`; without enemies still `Actor 1`. *Only the hero* reads with `actor=hero` and `before`. The API does not say how many steps of the hero there are up to a step, so the list grows while the user scrolls. At most 1,000 of these steps are kept. `from` was not needed.
- Tooltip of a cell with enemies: `(0,2) enemy 2, not visible to the hero, seen by an enemy`.

## T-8 Rules
- `simulation.md`: order of a turn, new line on `AllSteps` and `Steps`, one observation per call of `DecideAsync`.
- `decision.md`: `DecisionSetup`, `SideBrains`, Chaser, path search.
- `host-api.md`: `modelId` is that of the hero. Part (b) has to change this again.
- `statistics.md`: nothing in it is wrong, not changed.

## Tests
- New: `EnemyFieldsTests`, `EnemyPagesTests`, `HeroJournalTests`; additions for map, trail and texts. `TestEpisode` can have enemies.
- Adapted: the hint of *Steps from / to* (new text), the addresses of the API client, the fakes. `PathIsNotSentWithTheTurnLimit` became `PathIsNotSentWithALostEpisode` with both outcomes.

## Noticed, not changed
- Two equal notifications at the same moment break the drawing (`Notification` as a key). Seen only with the fake clock.
- *Steps per second* of the player counts the steps of all actors; its label does not say so.
- The summary of `SeriesComparisonDto.SameConditions` still says "except the brain".
- Every step carries the whole area of the enemies. With 50 enemies on 150x100 a page of 100 steps can be large; not measured.

## To look at in the browser
1. Run at 1700 px: two lines with 0 enemies, a third one with 3. Is the title *Enemies* in line with the fields?
2. Start series at 1700 px, four rows with long names and a seed per row: one line each, nothing cut in the narrower fields.
3. Colors (AC-25): grey, red, blue and the mix side by side; the trail on the mix; a catch.
4. Journal with *Only the hero*: scroll down for a long time, back up, and while it plays. Does the list grow without jumps?
5. 50 enemies on 150x100 at 5 steps per second and at 50; and 300 steps without enemies against the 63 s.
6. The buttons of the player with the new switch: does the map lose a line of height?

## Open questions
Only the blocker.
