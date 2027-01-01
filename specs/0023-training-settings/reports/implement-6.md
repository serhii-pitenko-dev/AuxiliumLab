# Implement 6: T-16

Done: T-16 (requirement 23). Nothing is committed. Only documents and code comments changed: no behaviour, no tooltip, no test.

## Tests
- On the final state: `dotnet build` without warnings, `check-references.ps1` exit 0, all six unit test projects passed: 3667 tests, none failed or skipped.
- No integration tests were run: no text that a test checks has changed.

## What was done
**`docs/architecture/glossary.md`**
- New: *Typed number of enemies*, *Room for the enemies*, *Hit into a wall*, *Chosen actor*, *Move probabilities*.
- Changed: *Blocked step* (any actor; the figure is still only of the hero), *Setting of the enemies* (no longer "at most 50" as the only limit), *Recording*, *Journal*, *Stage* (2x1 to 150x100).

**`docs/architecture/overview.md`** (286 lines)
- Stages from 2x1, proposals from 10x10; the typed number; what the reward consists of.
- New paragraph *Room for the enemies*: where it is checked and where not.
- Format version 4 of recordings, 2 of ready maps, and the move probabilities.
- Player: list of the actors, steps of one actor, move probabilities.

**Comments that named old facts**

| File | Old statement |
|---|---|
| `Simulation/Contracts/StepPage.cs` | gaps only when the steps of the hero were asked for |
| `Simulation/Contracts/MapSettings.cs`, `Api.Dtos/EnemySettingsDto.cs` | too many enemies only give a map with fewer; now they are refused |
| `Api.Dtos/EnemyOptionsDto.cs`, `SharedKernel/EnemyAmount.cs` | 50 as the only limit |

## How I searched
Text search in `src`, `tests`, `docs`, `contracts`, `ml`, `engineering` and `.claude` for: 10x10 and other smallest sizes, *only the hero* and the old class names, format versions, decimals, 50 and "most enemies", *blocked*, rewards and penalties, probabilities, journal. I read the hits, not every file. The tooltips in `SettingTexts.cs` were read completely: T-4 to T-15 had already changed them, and I found nothing old in them.

## Rule files (not edited)
No rule is wrong. Two are incomplete, because `EnemyAmount` now also calculates the room. Proposed text:
- `.claude/rules/frontend.md`, line 19: "... `EnemyAmount` and `EnemyWay` for the number of enemies on a map **and the room for them**; ..."
- `.claude/rules/shared-kernel.md`, line 10: "... so that the UI and Host calculate the number of enemies **and the room for them** with the same code."

Optional new line for `.claude/rules/simulation.md`: "Whether the enemies have room is checked only for new work (`EnemyRules.Calculate`, `TrainingSettingsValidator.Check`), for series and trainings after the lookup of the request key; never in `EpisodeSetupValidator.Validate`, which runs for every episode."

## ADRs
I found none that contradicts the feature (searched by the same words, not read completely).

## Deviations and open questions
- None.
