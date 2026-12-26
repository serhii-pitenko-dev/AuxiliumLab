# Review round 1: 0019-statistics-charts

Reviewed commit: `6fc9a95c01a7559c6c68fbce2f6d42288dad498a`, whole feature against base `81067006b86b7b0deea220b90abce2cb1487c4f7`. **Verdict: approve.** No blocker, no major, 2 minor, both only in documents. (Report of the reviewer, shortened by the Architect.)

Code, tests and documents were read; nothing was built or run except the reference checker (the tests: test-1.md).

## Mechanical checks
All pass: `check-references.ps1`; no forbidden randomness or time; `Domain/` without `Infrastructure` or external libraries; only Host and Migrations call `Add<Context>`; ADR 0004; no new package, project reference, JavaScript or `MarkupString`.

## Fixed findings
TD-1 and TD-2 confirmed.

## New findings
- **RV-1, minor.** `overview.md:200`, `glossary.md:54`: the point at the end of a stage is missing, and that the 1/100 counts since the point before.
- **RV-2, minor.** `.claude/rules/simulation.md:32`: what a point counts is not only in `PointRecorder`: the reward of the enemies is divided by the number placed in `TrainingGames.End` (as plan D-3 says).

## Focus
Nothing is lost or counted twice; the figures are those of the right learning and side; the reading of the page is complete also at the end of a training; missing is never 0; names are only text: confirmed. A very long training: Host keeps only sums, at most about 1,010 rows per training. 30 series in one request: at most about 18 s, calculated from the figures of 0008, limit 60 s.

AC-20 (speed) is not proven: waived by the user, see `state.md`.

## For the merge
The contract has changed: with an old image of the trainer every training fails at its first learning. `docker compose build trainer`, then `docker compose up -d --wait`, and the migration `TrainingPoints`.
