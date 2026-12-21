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
   - a new file every day and whenever the current one reaches 100 MB; the newest 10 files are kept, about 1 GB at most. Older ones are deleted when a new file is opened;
   - there is one kind of file: `Debug` lines go to the same file, not to a separate one.
2. **Line format in the file.** Timestamp with offset, level, TraceId, source class, message, remaining properties as JSON, then the full exception with its stack trace.
3. **Levels.** In `src/AiSandBox.Host/appsettings.json`:
   - our code (`AiSandBox`): `Information`;
   - everything else: `Warning`, except the HTTP request line and Host's start and stop messages, which stay at `Information`;
   - the `AiSandBox` entry is always present in the file: Serilog does not notice an entry that is added while Host runs.
4. **Switching.** Changing the `AiSandBox` level to `Debug` and back in the `appsettings.json` that the running Host reads takes effect without a restart. Framework messages stay at `Warning`.
5. **No new code or packages for logging.** All of the above is Serilog configuration. If it turns out to need code, that is a plan-stage finding for the user.
6. **Skill `debug-logs`** (`.claude/skills/debug-logs/SKILL.md`), which the agent can use on its own when it investigates a failure. Steps:
   1. read the existing log first: the answer may already be there;
   2. set `AiSandBox` to `Debug`, reproduce the problem, read the log by searching for the TraceId, class or ids, not by loading the whole file;
   3. set the level back to `Information` in every case, also when the cause was not found, and check with `git diff` that `appsettings.json` has no leftover change;
   4. once the problem is fixed, stop Host and delete the `host-*.log` files (Windows does not delete the file that a running Host writes). If the cause was not found, keep the files and say where they are. A Host that the agent did not start is stopped only with the user's consent.
7. **Rule for our code** (`.claude/rules/shared.md`):

   | Level | What |
   |---|---|
   | `Error` | An unexpected failure, with the exception |
   | `Warning` | An expected failure or a degraded state |
   | `Information` | Rare events: a series started, finished, was cancelled, with its result |
   | `Debug` | Details for finding a problem: episode start and end, every step (observation, decision, result) |

   - Nothing that happens per episode or per step is logged at `Information` or above, except a failure.
   - Messages are structured (named properties, no string interpolation). A `Debug` message on a per-step path costs nothing noticeable when `Debug` is off: its arguments are not built.
   - No secrets at any level.
8. **Docs.** `docs/architecture/overview.md` and `CLAUDE.md` mention the log folder, the switch and the skill.

## Acceptance criteria
- AC-1 [one-off]: Given Host is started with `dotnet run --project src/AiSandBox.Host` from the repository root, when a client sends `GET /api/health`, then `src/AiSandBox.Host/logs/host-<date>.log` contains the request line with a TraceId, and `git status` shows no new files.
- AC-2 [test]: Given Host with its committed logging configuration, when a request fails with an unexpected exception, then the log file has one `Error` line with the TraceId of the request, followed by the exception type, message and stack trace.
- AC-3 [test]: Given Host with its committed logging configuration, when a logger of an `AiSandBox.*` class and a logger of a `Microsoft.*` class each write a `Debug`, an `Information` and a `Warning` message, then the file has `Information` and `Warning` of the first and only `Warning` of the second.
- AC-4 [test]: Given a running Host, when the `AiSandBox` level in its `appsettings.json` is changed to `Debug` and later back to `Information`, then `AiSandBox.*` `Debug` messages appear in the file only in between, `Microsoft.*` `Debug` messages never appear, and Host was not restarted.
- AC-5 [one-off]: Given the committed file settings with only the size limit lowered, and 12 older `host-*.log` files plus one file with another name in the folder, when Host writes past the limit several times, then new files are opened, at most 10 `host-*.log` files remain, the oldest are gone, and the other file is untouched.
- AC-6 [one-off]: Given the committed `appsettings.json`, when it is read, then the limits are 100 MB, daily and 10 files, and the `AiSandBox` level is `Information`.
- AC-7 [one-off]: Given a disposable copy of the repository in which one endpoint has a bug that only a `Debug` message reveals, when an agent follows the skill, then it finds the cause from the log, `git diff` shows no change in `appsettings.json`, and no `host-*.log` file is left.
- AC-8 [one-off]: Given the unit tests have run, when the repository is checked, then the tests wrote nothing to `src/AiSandBox.Host/logs/`.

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
  - the line format of requirement 2 works, including the TraceId (a line with an exception was not tried);
  - a second Host in the same folder wrote to its own file (`host-<date>_001.log`).
- Feasibility checks for the plan stage:
  - F1: AC-4 can be tested with the in-memory test host and a temporary `appsettings.json`, without touching the committed one.

## Open questions
- None from the discussion. The numbers in requirement 1 (100 MB, 10 files) are the Architect's proposal.
