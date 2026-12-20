# Stage: preflight

Goal: the environment is ready before work on the feature starts.

1. Create the feature branch from `main`, merge the unmerged dependency branches and record `base commit` (see Git in SKILL.md); on resume, switch to the existing branch. Then run `pwsh -NoProfile -File .claude/skills/architect/scripts/preflight.ps1`.
2. Each check prints `OK`, `WARN` or `FAIL`. Any `FAIL` is a blocker: in interactive mode do the action below and re-run; in batch mode park the feature.

| Check | FAIL means | Action (interactive mode) |
|---|---|---|
| git | uncommitted changes | show `git status --short`, ask whether to commit or stash |
| docker | daemon not reachable | ask the user to start Docker Desktop |
| database | container not running | ask the user to start it (command TBD) |
| ports | a required port is taken | show the owning process, ask the user |
| playwright | a test project uses Playwright but browsers are not installed | ask the user to install them (command in the output); do not install yourself |
| build | solution does not build at `base commit` | tell the user; fix before new work |
| unit-tests | unit tests are red at `base commit` (baseline) | show the failing tests (listed in the output), ask the user |

3. `web: WARN` (no internet access): continue, but research is impossible; note it in `state.md` (and the run summary in batch mode).
4. `WARN` for an item that does not exist yet is expected (database container, ports, Playwright test project, solution, unit test projects); mention it and continue.
5. No `FAIL`: record the result in `state.md`, including `baseline` (unit test count, all green), commit on the feature branch and move to `plan`. The tester compares against this baseline.
