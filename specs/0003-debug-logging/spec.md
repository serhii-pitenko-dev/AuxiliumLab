---
id: 0003-debug-logging    # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Debug logging to a file

## Problem
When a run misbehaves or fails, the AI agent that investigates it needs to see what our code did. Today Host logs only to the console: the log, including stack traces, is gone when Host stops, and there is no agreed way to get more detail. This feature adds a log file, a level switch in `appsettings.json` and a skill for the agent, so that the simulation code of 0004 is written with useful logs from the start.

## Scope
- In scope:
  - A log file written by Host, limited in size.
  - Levels: our code separately from the framework, changed in `appsettings.json` without restarting Host.
  - A skill for the agent: switch on `Debug`, reproduce, read the log, restore the level, delete the log files.
  - A rule on what our code logs at which level.
- Out of scope:
  - The simulation log messages themselves, and the series and episode ids in them (feature 0004).
  - The result of a series and the reason it failed, in the database and in the UI (features 0004, 0005). They are application data, not logging.
  - Logs or error records in the database; internal exceptions in the UI.
  - Changing the level through the API; a log viewer; sending logs to an external system.
  - Changes to OpenTelemetry tracing and metrics.

## Requirements
1. **Log file.** Host writes its log to the console, as today, and to a file:
   - `logs/host-<date>.log` in Host's working directory (`src/AiSandBox.Host/logs/` when it is started with `dotnet run --project` or from Visual Studio). The folder is git-ignored;
   - a new file every day and whenever the current one reaches 100 MB (`104857600` bytes); the newest 10 files are kept, about 1 GB in total. Older ones are deleted when a new file is opened;
   - there is one kind of file: `Debug` lines go to the same file, not to a separate one;
   - `Debug` lines go only to the file; the console shows `Information` and above, including errors;
   - if the file cannot be written, Host still starts and serves requests, and the console log keeps working.
2. **Line format in the file.** Timestamp with offset, level, TraceId (an empty `[]` outside a request), logger category, message, remaining properties as JSON, then the full exception with its stack trace.
3. **Levels.** In `src/AiSandBox.Host/appsettings.json`:
   - our code (`AiSandBox`): `Information`;
   - everything else: `Warning`, except the HTTP request line and Host's start and stop messages, whose minimum level is `Information` (the request line of a 5xx response is an `Error`, Serilog's default);
   - the `AiSandBox` entry is always present in the file: Serilog does not notice an entry that is added while Host runs.
4. **Switching.** Changing the `AiSandBox` level to `Debug` and back in the `appsettings.json` that the running Host reads takes effect without a restart. Framework messages stay at `Warning`.
5. **No new production code or packages for logging.** All of the above is Serilog configuration; tests may need fixtures. If it turns out to need code, that is a plan-stage finding for the user.
6. **Skill `debug-logs`** (`.claude/skills/debug-logs/SKILL.md`), which the agent can use on its own when it investigates a failure. Steps:
   1. read the existing log first: the answer may already be there;
   2. note the current `AiSandBox` level and the current `git diff` of `appsettings.json`; set the level to `Debug`, changing only this value;
   3. reproduce the problem and check that a fresh line reached the newest `host-*.log` file (the name can have a suffix such as `_001`); if none did, report that the file log does not work instead of concluding that nothing happened;
   4. read the log by searching for the TraceId, category or ids, not by loading the whole file; do not copy secrets from it into reports;
   5. restore the noted level in every case, also when the cause was not found, and check that the diff is the same as in step 2;
   6. delete the `host-*.log` files only after the fix is verified. First look for errors with another cause: if there are any, or the cause was not found, keep the files and report them. Windows does not delete the file that a running Host writes, so stop Host first. A Host that the agent did not start is stopped only with the user's consent; without it the file stays and is reported.

   The implementer and the tester can use the skill: `.claude/agents/implementer.md` gets the `Skill` tool, and both get one line on when to use it.
7. **Rule for our code** (`.claude/rules/shared.md`):

   | Level | What |
   |---|---|
   | `Error` | An unexpected failure of the program, with the exception |
   | `Warning` | An expected failure of the program or a degraded state |
   | `Information` | Rare events: a series started, finished, was cancelled, with its result |
   | `Debug` | Details for finding a problem: episode start and end, every step (observation, decision, result) |

   - Nothing that happens per episode or per step is logged at `Information` or above, except a failure of the program. A lost episode or an invalid move is a game outcome, not a failure.
   - Messages are structured (named properties, no string interpolation). Arguments that exist only for a `Debug` message (for example a formatted observation) are not built when `Debug` is off. The cost on the per-step path is measured in 0004.
   - Our code never passes secrets to a log call or puts them into an exception message.
8. **Tests.** Every test that starts Host, existing and new, writes its log to its own temporary folder, removed afterwards. The other logging settings stay the committed ones, except a level that a test changes on purpose. The working directory of the test process is not changed.
9. **Docs.** `docs/architecture/overview.md` and `CLAUDE.md` mention the log folder, the switch and the skill.

## Acceptance criteria
- AC-1 [one-off]: Given Host is started with `dotnet run --project src/AiSandBox.Host` from the repository root, when a client sends `GET /api/health`, then `src/AiSandBox.Host/logs/host-<date>.log` contains the request line with a TraceId, and `git status` shows no new files.
- AC-2 [test]: Given Host with its committed logging configuration, when a request fails with an unexpected exception, then the log file has exactly two `Error` events with the TraceId of the request: one from the exception handler with the exception type, message and stack trace, and the request line with status 500. Each has a timestamp with offset, a logger category and valid JSON for the remaining properties.
- AC-3 [test]: Given Host with its committed logging configuration, when loggers of an `AiSandBox.*`, a `Microsoft.*` and a third-party category each write a `Debug`, an `Information` and a `Warning` message, then the file has `Information` and `Warning` of the first and only `Warning` of the other two, and it has Host's start message and the request line. With `AiSandBox` at `Debug` its `Debug` message is in the file and not on the console.
- AC-4 [test]: Given one running Host with its own copy of `appsettings.json`, when the `AiSandBox` level is changed to `Debug` and later back to `Information`, and a different `Debug` message is written before, during and after, then only the middle one is in the file; an `Information` message is there from all three phases, and no `Microsoft.*` `Debug` message is.
- AC-5 [one-off]: Given the committed file settings with only the size limit lowered, in a disposable folder with 12 older files with valid names (`host-<yyyyMMdd>.log`) plus one file with another name, when Host writes past the limit several times on one day, then new files are opened, the newest 10 `host-*.log` files remain, and the other file is untouched.
- AC-6 [one-off]: Given the committed `appsettings.json`, when it is read, then the limits are `104857600` bytes, daily and 10 files, and the `AiSandBox` level is `Information`.
- AC-7 [one-off]: Given a disposable copy of the repository in which one endpoint has a bug that only a `Debug` message reveals, and in which `appsettings.json` already has another local change, when the implementer fixes the bug with the skill, then the cause comes from the log, the diff of `appsettings.json` is the same as before, and no `host-*.log` file is left. When the reproduction does not show the cause, the level is restored too, and the log files are kept and reported.
- AC-8 [one-off]: Given the unit tests have run, when the repository is checked, then there is no log file from the tests in `src/AiSandBox.Host/logs/`, in the test output folders or in the temporary folder.
- AC-9 [test]: Given a log folder that cannot be created, when Host starts and a client sends `GET /api/health`, then the response is 200.

## Constraints and assumptions
- Constraints:
  - `appsettings.json` is committed, so a level left at `Debug` would reach the repository; requirement 6 covers it.
  - The limit counts files, not days: with a lot of `Debug` output ten files can fill within a day and the start of a long run is lost. The agent should reproduce one episode, not a whole series.
- Trial build: not needed (no new project, package or service). `Serilog.Sinks.File` 7.0.0 is a dependency of `Serilog.AspNetCore` 11.0.1, which Host already references.
- Verified 2026-12-21 with the current Host in a scratch folder, configuration only, on Windows:
  - a level changed in `appsettings.json` took effect while Host ran, in both directions; an override entry added while Host ran was ignored;
  - deleting the current log file while Host ran was refused;
  - with a small size limit new files were opened, the oldest were deleted, and a file with another name was kept; the cleanup ran when a file was opened;
  - the levels of requirement 3 kept the request line and the start messages;
  - the line format of requirement 2 works, including the TraceId and an exception with its inner exception;
  - a failed request gave two `Error` events with the same TraceId (exception handler and request line);
  - a minimum level on the console sink kept `Debug` lines out of the console while the file got them;
  - with the log folder blocked Host started, answered requests and logged to the console;
  - a second Host in the same folder wrote to its own file (`host-<date>_001.log`).
- Feasibility checks for the plan stage:
  - F1: AC-4 can be tested with the in-memory test host and a temporary `appsettings.json`, without touching the committed one.

## Open questions
- None. External review: `reports/spec-review.md`.
