# Stage: preflight

Goal: the environment is ready before unattended work starts.

1. Run `powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/architect/scripts/preflight.ps1`.
2. Each check prints `OK`, `WARN` or `FAIL`:

| Check | FAIL means | Action |
|---|---|---|
| git | uncommitted changes | interactive: show `git status --short`, ask; batch: blocker |
| docker | daemon not reachable | ask the user to start Docker Desktop |
| database | container not running | ask the user to start it (command TBD) |
| ports | a required port is taken | show the owning process, ask the user |
| web | (WARN only) no internet access | continue; research is impossible, note it in `state.md` and the run summary |
| playwright | a test project uses Playwright but browsers are not installed | ask the user to install them (command in the output; needs PowerShell 7). Do not install yourself |
| build | solution does not build on the base branch | blocker: fix before new work |

3. `WARN (not configured)` is expected until the item exists (database container, ports, Playwright test project, solution); mention it and continue.
4. Any `FAIL` is a blocker (see SKILL.md). All `OK`/`WARN`: record the result in `state.md`, move to `plan`.
