---
id: 0008-results       # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Results: statistics, recordings, starting from a saved state

## Problem
A finished series (0007) gives only counters. The user cannot see how well a brain plays, cannot look at a single episode, and cannot play on from an interesting position. This feature adds the figures of a series, the comparison of series, step-by-step recordings of chosen episodes, and series that start from a ready map. The UI (0005) shows all of it.

## Scope
- In scope:
  - Figures of a series and several series side by side; the shortest path of every map.
  - Recording episodes that match a filter, with all steps; reading and deleting recordings.
  - A series from a step of a recording or from a map given as JSON.
  - API for all of this.
- Out of scope:
  - Every screen, playing a recording in the UI, SignalR (feature 0005).
  - The event bus: it comes with the first feature that needs it.
  - Automatic cleaning of the database; deleting a single recording; recording an episode after it has ended.
  - Results of single episodes without a recording in the API.
  - Enemies and their way to lose; limited vision (feature 0009).

## Requirements
1. **Shortest path.** The smallest number of steps from the actor's cell to the exit on the initial map, with the four move directions around the blocks; turns do not matter. It is at least 1. It is a new value of the episode result of spec 0004 and is saved with the results of spec 0007. Results saved before this feature have none.
2. **Figures of a series**, calculated from its saved results at the moment of the request, in every state of the series:

   | Figure | Definition |
   |---|---|
   | Won, lost, failed; episodes in total | as in spec 0007 |
   | Success rate | won / (won + lost) |
   | Losses by reason | number of lost episodes per outcome; today only *turn limit reached* |
   | Steps and turns of the won episodes | average, median, minimum, maximum |
   | Share of blocked steps | all blocked steps / all steps, over won and lost episodes |
   | Path compared with the shortest | the average over the won episodes of steps / shortest path; 1 is perfect |

   - Lost episodes are not part of steps, turns and path: they always end at the turn limit and would distort them.
   - A figure without any episode to calculate it from is empty, not 0. Results without a shortest path are left out of the path figure only.
   - The median of an even number of values is the mean of the two middle ones.
   - All figures of one series come from the same moment.
3. **Comparison.** Figures of 1 to 10 series in one request, in the order asked for, each with its state, settings, seed and start (requirement 7). The answer says whether the series had the *same conditions*: the same episode settings except the brain, the same number of episodes, and the same maps, which means the same series seed for generated maps, or an equal ready map. It is information, not an error: any series can be compared.
4. **What is recorded.** The start of a series can have a `recording` part. Without it nothing is recorded; this is the default.

   | Field | Default | Limits |
   |---|---|---|
   | Outcome | any | *exit reached* or *turn limit reached* |
   | Steps, from and to | no limit | 1 to 100,000, from <= to |
   | Path compared with the shortest, from and to | no limit | 1 or more, from <= to |
   | Maximum number of recordings | 100 | 1 to 1,000 |

   - An episode matches when it meets all given conditions; both ends of a range are included. With a `recording` part without conditions every episode matches.
   - The path condition matches only won episodes; together with the outcome *turn limit reached* it is an error (400).
   - The settings belong to the series, stay the same when it is resumed and are part of its answer in the API.
5. **Recording.**
   - A matching episode is recorded with its initial state and all its steps, until the series has its maximum number. These are the first matching episodes to finish, so with several threads the choice can differ between two runs; what is recorded for an episode number does not.
   - A recording is saved in the same transaction as the result of its episode: there is never one without the other, and a crash loses both or none. The maximum counts over all runs of a series and is never exceeded.
   - Failed and cancelled episodes are not recorded.
   - Steps are kept in memory only while the series can still record, and only for episodes in progress and recordings waiting to be saved. In addition to the rules of spec 0007 a save starts when the waiting recordings reach 16 MB of JSON; when 16 MB more wait during a save, no new episode starts.
   - There is no special rule for long episodes.
6. **Format of a recording.** One row per recording. In columns: series, episode number, format version, time of saving. The body is `jsonb`, with readable names:

   ```json
   {
     "initialState": { "width": 10, "height": 10, "objects": [{ "id": 1, "kind": "actor", "x": 0, "y": 4 }] },
     "steps": [{ "number": 7, "turn": 3, "actor": 1, "action": "right", "result": "moved",
                 "changes": [{ "id": 1, "x": 4, "y": 2 }] }]
   }
   ```

   - A step holds only the changes, never the whole map. The state after any step is the initial state plus the changes up to it (requirement 10 of spec 0004). Viewing never asks a brain and never runs the rules.
   - This feature writes version 1. Whoever changes the format raises the version and keeps the reading of all earlier ones; the API always answers in the current form. A recording with an unknown version or an unreadable body is an error with its own code (500) and an `Error` in the log; the other recordings stay readable.
7. **Series from a ready map.** The start of a series has exactly one source of its maps:

   | Source | Given | Every episode gets |
   |---|---|---|
   | Generated (default) | width, height, block share | its own map |
   | Step of a recording | series, episode number, step from 0 (the initial state) to the last one | the same map |
   | JSON | a state in the form of `initialState` | the same map |

   - Everything else is a normal series: number of episodes (1 for a single game), seed, turns, speed, brain, threads, queue, stop, resume, cancel, statistics, recording. Every episode has its own seed, so the Random brain plays each one differently; a deterministic brain plays all of them alike.
   - The new episodes start fresh, as in spec 0004: only the map is taken from the recording, not its turn, counters, brain or settings.
   - Two sources, or a ready map together with width, height or block share, are an error (400).
   - The rules of spec 0004 for a ready state apply and are checked before the series is accepted; the answer (400) names the problem. So a step after which the actor is on the exit is refused. An unknown series, recording or step is 404.
   - The series keeps its own copy of the map with a format version. Deleting the recording or its series changes nothing for it. The API shows where the map came from (series, episode, step, or JSON), also when that no longer exists.
8. **Deleting.** Only the user deletes; nothing is removed automatically.
   - Cancel (spec 0007) also deletes the recordings of the series, in the same transaction.
   - A new command deletes all recordings of a series and keeps its results and figures. It is refused (409) while the series is `Running`. With no recordings it changes nothing and is not an error. A series resumed afterwards can record up to its maximum again.
9. **API.** The rules of spec 0007 for errors, paging and numbers apply.

   | Request | Success |
   |---|---|
   | `POST /api/series` | as before, with the optional parts `recording` and the source of the map |
   | `GET /api/series`, `GET /api/series/{id}` | as before, with recording settings, number of recordings and source of the map (not the map itself) |
   | `GET /api/statistics?seriesId=1&seriesId=2` | 200, figures and *same conditions*; 1 to 10 different ids; an unknown one is 404 |
   | `GET /api/series/{id}/recordings?skip=&take=` | 200, by episode number: number, outcome, turns, steps, blocked steps, shortest path, seed, time of saving; and for the series the number of recordings, the maximum and the number of saved results that match the filter |
   | `GET /api/series/{id}/recordings/{number}` | 200, the same values and the body |
   | `DELETE /api/series/{id}/recordings` | 204 |

10. **Logging.** `Information`: recordings of a series were deleted (id, how many); the message of an accepted series names its source of the map and whether it records. Nothing per recorded episode above `Debug`.
11. **Boundaries.** Simulation owns results, recordings and maps (schema `simulation`, one migration) and offers the sums and medians of a series through its `Contracts/`, calculated by the database. Statistics owns the meaning: rates, comparison, *same conditions*; it asks Simulation through that contract and stores nothing. Its schema from spec 0002 stays empty. Host talks to both. New project: `AiSandBox.Statistics.UnitTests`.
12. **Docs.**
    - `docs/architecture/glossary.md`: recording, recording filter, shortest path, figures, same conditions, ready map.
    - ADR 0002: Statistics asks Simulation through its contract instead of receiving events. ADR 0003: the same with the reason (a copy can differ from the results after a crash), no event bus until a feature needs it, the recording format and the rule for versions; "Statistics consistency", "Step buffer memory" and "Episode recording storage" leave "Still open"; "Event bus semantics" waits for its first user.
    - `docs/architecture/overview.md`: contents of the projects, the flow of a series, what exists after this feature.
    - `.claude/rules/`: `statistics.md`, `simulation.md`, `host-api.md`: the same decisions; `simulation.md` also the rule for format versions.

## Acceptance criteria
The means of spec 0007 apply: own decision services, no fixed delays, database tests in `AiSandBox.IntegrationTests`.

- AC-1 [test]: Given hand-written maps (exit next to the actor, a free grid, a detour around blocks), when an episode runs, then its result has the known shortest path. Given many generated maps, then it equals that of an independent search. A scripted brain that walks a shortest path has steps equal to it.
- AC-2 [test]: Given saved results with hand-calculated figures (an odd and an even number of won episodes, lost ones, blocked steps, one result without a shortest path), when the statistics are read, then every figure of requirement 2 equals the calculated one.
- AC-3 [test]: Given a series without results, one with only lost and one with only failed episodes, when the statistics are read, then figures without episodes are empty, the success rate of the second is 0, and nothing fails.
- AC-4 [test]: Given a held back running series, when the statistics are read, then they cover exactly the saved results.
- AC-5 [test]: Given two series that differ in nothing, only in the brain, in one episode setting, in the seed, in the number of episodes, or in the ready map, when they are compared, then *same conditions* is true for the first two pairs and false for the others; two series with an equal ready map and different seeds have the same conditions. The order of the answer is the order of the request.
- AC-6 [test]: Given no `recording` part, when a series runs, then it has no recordings. Given an empty one, then the first 100 episodes to finish are recorded.
- AC-7 [test]: Given scripted episodes just inside, on and just outside every limit of the filter, won and lost, when the series runs, then exactly those that meet all conditions are recorded, and the number of matching results is right also above the maximum.
- AC-8 [test]: Given a maximum of 5, 8 threads and episodes that end at the same moment, when the series runs, then it has exactly 5 recordings. Given it is stopped with 3 and resumed, then it ends with 5.
- AC-9 [test]: Given the real Host and the Random brain, when a recorded episode is read through the API, then its initial state, steps and result equal those of the same episode run directly (spec 0004), and the changes give the state after every step.
- AC-10 [test]: Given a save with recordings that fails, or a stop or a crash before it, when the database is read, then no recording is without a result and no matching result below the maximum is without its recording after the series was resumed and ended.
- AC-11 [test]: Given a held back save and episodes with large recordings, when 16 MB more wait, then no new episode starts, and after the release all are saved. Given the maximum is reached, then no steps are kept any more.
- AC-12 [test]: Given a version 1 recording stored with the tests as a file, when it is put into the database and read, then the answer equals the expected one. Given an unknown version and an unreadable body, then the answer is 500 with the code, one `Error` is logged and the other recordings are readable.
- AC-13 [test]: Given a recording, when a series of 20 episodes starts from step 0, from a middle step and from the last step of a lost episode, then every episode starts from exactly that state with a fresh turn and counters, and the series ends with 20 results. With the Random brain more than one sequence of actions occurs.
- AC-14 [test]: Given the last step of a won episode, a step that does not exist, an unknown recording, each invalid state of spec 0004 as JSON, two sources, or a ready map with a width, when a series is started, then the answer is 400 or 404 as requirement 7 says and nothing is saved.
- AC-15 [test]: Given the initial state of a recording taken from the API, when it is sent as JSON, then the series is accepted and runs on an equal map.
- AC-16 [test]: Given a series from a recording that is stopped, when the source series is cancelled and Host is started again, then the series can be resumed, runs on the same map and still shows its source.
- AC-17 [test]: Given a series with recordings, when it is cancelled, then neither results nor recordings are left. When only its recordings are deleted, then the results and figures are unchanged; while it is `Running` the answer is 409 and nothing changes; a second deletion is 204.
- AC-18 [test]: Given each field of `recording` just outside its limits, from > to, or a path condition with *turn limit reached*, when a series is started, then the answer is 400 with the field and nothing is saved. Each limit value is accepted. For statistics 0, 11 and repeated ids are 400, an unknown one 404.
- AC-19 [one-off]: Given a Release build and the measurement of AC-25 of spec 0007 (100,000 episodes, 12 threads), when it runs without recording, with a filter that matches nothing and with 1,000 recordings, then the report has the episodes per second and the peak memory of each. Without recording the speed is at most 5% below that of feature 0007 on the same computer.
- AC-20 [one-off]: Given a series with 1,000,000 results, when its statistics are read, then the answer takes less than 2 seconds. The longest possible recording (100x100, 100,000 steps) is saved and read through the API; the report has times and size.
- AC-21 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes. The migration applies to an empty database and to one with results of feature 0007, which stay and get no shortest path; a second run applies nothing.

## Constraints and assumptions
- Constraints:
  - A context reads only its own schema (ADR 0003), so the database calculates the figures inside Simulation.
  - The result of an episode and the start of a series get new fields; the reference episode of AC-16 of spec 0004 gets the shortest path, its other values must not change.
- Trial build: passed 2026-12-21 on a copy of the repository, SDK 11.0.101, with the new project `AiSandBox.Statistics.UnitTests`: 0 warnings, 0 errors, no reference violations, the test ran. No new packages.
- Verified 2026-12-21 with throwaway programs (a separate `postgres:18` container, synthetic data, the development computer):

  | What | Result |
  |---|---|
  | Figures with medians, 1,000,000 results of one series, SQL | 0.4 to 0.5 s |
  | A reduced set of them through EF Core 11 with the Npgsql provider 11.0.0 | 0.2 to 0.4 s |
  | Stored size of a recording: 10x10 with 600 steps (the most with default settings) | 9 KB (JSON 60 to 70 KB) |
  | Stored size of the longest possible recording, 100x100 with 100,000 steps | 1.6 MB (JSON 11 to 12 MB) |
  | Saving / reading and parsing the recording of 600 steps, warmed up | 3 to 6 ms / 6 to 8 ms |
  | The same for 100,000 steps | 0.4 to 0.5 s / 0.4 to 0.6 s |
  | JSON written as text to `jsonb` and read back | equal content |
  | Shortest path, 10x10 / 100x100 | 2 µs / 57 µs |

  Short arrays instead of named fields would save only about a quarter of the stored size, so the readable form was chosen.
- Spec 0007 names this feature for the event bus. The user decided on 2026-12-21 that it does not come here.
- Feasibility checks for the plan stage: none.

## Open questions
- For the user, proposals of the Architect that were not discussed one by one: *same conditions* in the comparison (requirement 3); a path condition only for won episodes (4); recordings cannot be deleted while the series runs (8); the size limit of 16 MB (5).
