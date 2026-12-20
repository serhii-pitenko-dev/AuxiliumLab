# Stage: preflight

Goal: make sure the environment is ready before work starts.

1. Run `powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/architect/scripts/preflight.ps1`.
2. Read the output. Each check prints `OK`, `WARN` or `FAIL`.
3. Act on results:
   - `git: FAIL (uncommitted changes)`: show `git status --short` to the user and ask whether to commit, stash or continue. Do not stash or discard yourself.
   - `git: WARN (on main)`: propose a branch `feature/<id>` and create it after the user agrees.
   - `docker: FAIL`: ask the user to start Docker Desktop; needed for the database and integration tests.
   - `database: FAIL`: ask the user to start the database container (command TBD, e.g. `docker compose up -d db`).
   - `database: WARN (container name not configured)`: expected until the database container exists; mention it and continue.
   - All `OK`: continue.
4. Record the result in `state.md` and move to stage `spec`.
