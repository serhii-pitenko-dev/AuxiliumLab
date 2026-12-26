# Review round 1: 0014-enemies

Reviewed commit: `bfe558097c1f02f57f7fc704eebe565809419123`, whole feature against base `45d8f51c29aac46b52837beeda4bc81ca4a02145`. **Verdict: approve.** No blocker, no major, 5 minor. (Report of the reviewer, shortened by the Architect.)

All production code of the diff and the documents of `c7d2e49` were read, the tests skimmed; no build and no tests were run (test-1.md, pass (d)).

## Mechanical checks
All pass: `check-references.ps1`; no forbidden randomness or time in `Domain/` and `Application/`; `Domain/` without `Infrastructure` or external libraries; only Host and Migrations call `Add<Context>`; Host uses no type of the UI; codes of `AppException` from `ErrorCodes`; ADR 0004.

## Fixed findings
TD-1, TD-2, TD-3, TD-5 confirmed (TD-2 and TD-3 in the code only). TD-4 stays known.

## New findings
- **RV-1, minor.** `UI.Web/Features/Training/Start/TrainingForm.cs:139, 142, 284-291, 297-308`; requirement 27. New training can lock the vision radius at a value that is not the one of the model: `Enemies` with a hero model of radius 5, change to `Hero`, radius 3, back to `Enemies`. The field is disabled, shows 3 with "The one of the model", and Host refuses the start. The same for the enemies. Way out: choose another brain, then the model again.
- **RV-2, minor.** Documents with the state before the feature: `overview.md:23` ("Later: enemies"), glossary (*Same conditions*, *Failed episode*), `Api.Dtos/SeriesComparisonDto.cs:4`, `.claude/rules/decision.md:11`.
- **RV-3, minor.** `Statistics/.../SameConditions.cs:30-32`: code for a deleted model without an id, which cannot exist: the series keeps the id. The results are right; the test uses data that is never saved.
- **RV-4, minor.** `Simulation/Contracts/ProposedStages.cs:26, 67`: two overloads without a caller in production.
- **RV-5, minor.** `overview.md:96` and the glossary row *EpisodeSetup*: one brain, radius and speed for all actors.

## Review focus
Without enemies nothing changes; every decision is completed once with the reward of its owner; models per side, order of the locks and the pair in one transaction: confirmed. The migration `Enemies` updates `episode_results` in one command: about 2.4 s per million rows (measured up to 400,000), no finding.
