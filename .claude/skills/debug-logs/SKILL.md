---
name: debug-logs
description: Use when Host or a simulation run misbehaves or fails and the cause is not clear from the code or the test output. Reads Host's log file, switches our Debug messages on without a restart, reproduces the problem and restores the level.
---
# Find a cause in the debug log

Host logs to `logs/host-<date>.log` in its working directory: `src/AiSandBox.Host/logs/` when started with `dotnet run --project src/AiSandBox.Host`. A line: timestamp, `[level]`, `[TraceId]`, category, message, properties as JSON; an exception follows on the next lines. `Debug` lines are only in the file, not on the console.

1. **Read the existing log first.** The answer may already be there: search for `[ERR]` and `[WRN]` around the time of the failure. A wrong result without an error leaves neither: go on to step 2.
2. **Note the starting point:** the value of `Serilog:MinimumLevel:Override:AiSandBox` in the `appsettings.json` that the running Host reads (`src/AiSandBox.Host/appsettings.json` with `dotnet run`), and the output of `git diff -- src/AiSandBox.Host/appsettings.json`. The file can already have other local changes: they are not yours. Then set the level to `Debug`, changing only this value. It works within about a second, without a restart. Do not remove or rename the entry: an entry added while Host runs is ignored.
3. **Reproduce the problem** as small as possible: one request or one episode, not a whole series (the log keeps only the newest 10 files of 100 MB). Then check that a line with a fresh timestamp is in the newest `host-*.log` file; the name can have a suffix such as `_001`. If there is none, the file log does not work: report that, do not conclude that nothing happened. A fresh line without any `[DBG]` line means that either the level is not applied or the code on this path has no `Debug` message: read the code to tell which.
4. **Search, do not load the whole file:** by the time of the reproduction, TraceId, category (`AiSandBox.`) or ids. The TraceId of a request is in its request line: find that line by path and time. Old `Debug` lines stay in the file for a while, so always limit the search by time or TraceId. Do not copy secrets from the log into reports.
5. **Restore the level in every case**, as soon as the log is read and before the fix, also when the cause was not found or the work is interrupted: set the noted value back and check that `git diff` of the file is the same as in step 2. The file is committed, so a forgotten `Debug` would reach the repository.

If the log does not show the cause, say so. The implementer can add a missing `Debug` message to our code when it is useful for later problems too (levels: `.claude/rules/shared.md`); the tester only reports that it is missing. Unlike the level, new code needs a build and a restart of Host; then repeat steps 2 to 5.

Never delete log files: Serilog removes the old ones.
