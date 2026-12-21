# Stage: preflight

Goal: the environment is ready before work on the feature starts.

1. Create the feature branch from `main` and merge the unmerged dependency branches; batch mode: from the batch branch, without merges (see Git in SKILL.md); on resume, switch to the existing branch. Note `HEAD` (the `base commit`) but do not write `state.md` yet: the script checks that the working tree is clean.
2. Run `pwsh -NoProfile -File .claude/skills/architect/scripts/preflight.ps1`. Each check prints `OK`, `WARN` or `FAIL`. Exit code: 0 no `FAIL`, 2 at least one `FAIL`, anything else: the script itself did not finish, treat it as a `FAIL`. Any `FAIL` is a blocker: in interactive mode do the action below and re-run; in batch mode park the feature.

| Check | FAIL means | Action (interactive mode) |
|---|---|---|
| git | uncommitted changes | show `git status --short`, ask whether to commit or stash |
| sdk | `dotnet` missing, or no installed SDK satisfies `global.json` | show the output, ask the user to install the SDK; do not install yourself |
| docker | the Docker daemon is not reachable (the integration tests need it) | ask the user to start Docker Desktop |
| database | never FAIL. `WARN`: the Compose database (`aisandbox-postgres`, or `AUXILIUM_DB_CONTAINER`) is missing, stopped or not healthy | continue; start it with `docker compose up -d --wait` only for manual and one-off checks that use it (first time: `pwsh engineering/setup-local-db.ps1`) |
| ports | a required port is taken | show the owning process, ask the user |
| playwright | a test project uses Playwright but browsers are not installed | ask the user to install them (command in the output); do not install yourself |
| build | solution does not build at `base commit` | tell the user; fix before new work |
| references | a project reference is not in the allowlist (named in the output), or the checker could not run | tell the user; fix before new work |
| unit-tests | unit tests are red at `base commit` (baseline) | show the failing tests (listed in the output), ask the user |

3. `web: WARN` (no internet access): continue, but research is impossible; note it in `state.md` (and the run summary in batch mode).
4. `WARN` for an item that does not exist yet is expected (ports, Playwright test project); mention it and continue.
5. `sdk: WARN` (no `global.json` yet): compare the installed SDKs in the output with the SDK the spec requires. Missing: treat it as `FAIL`.
6. No `FAIL`: write `state.md` (`branch`, `from`, `base commit`, `baseline`: unit test count, all green; `stage: plan`), then commit on the feature branch. The tester compares against this baseline.
