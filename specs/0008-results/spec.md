---
id: 0008-results       # <feature>: folder name; dependencies live only in specs/queue.md
status: approved        # draft | approved
approved: 2026-12-21   # date, set by the architect only after the user's explicit approval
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
   - A figure without any episode to calculate it from is `null` in JSON, not 0; numbers of episodes are 0. Results without a shortest path are left out of the path figure only.
   - The path figure is the mean of the ratios of the single episodes, not all steps divided by all shortest paths. The share of blocked steps is the opposite: one division of two sums.
   - Sums do not overflow at the limits (1,000,000 episodes of 100,000 steps), and divisions keep their fractions. The API gives unrounded values; the UI rounds.
   - The median of an even number of values is the mean of the two middle ones.
   - Everything in the answer about one series (state, counters, figures) comes from the same moment: before or after a batch that is saved meanwhile, never a mixture. Several series in one request can be from different moments.
3. **Comparison.** Figures of 1 to 10 series in one request, in the order asked for, each with its state, settings, seed and start (requirement 7). The answer has one value *same conditions* for the whole request. It is true when all series have the same episode settings except the brain, the same number of episodes, and the same maps: all generated with the same series seed, or all from equal ready maps, wherever these came from.
   - Ready maps are equal when they have the same size and the same objects by id, kind and position in any order (as in spec 0004; the id of an actor also selects the random numbers of its brain). A generated and a ready source are never the same.
   - Threads, recording settings and the seed of series on a ready map are not compared. One series alone is always *same conditions*.
   - It is information about the settings, not about how many episodes have been run, and not an error: any series can be compared.
4. **What is recorded.** The start of a series can have a `recording` part. Without it nothing is recorded; this is the default.

   | Field | Default | Limits |
   |---|---|---|
   | Outcome | any | *exit reached* or *turn limit reached* |
   | Steps, from and to | no limit | 1 to 100,000, from <= to |
   | Path compared with the shortest, from and to | no limit | 1 to 100,000, at most 2 decimals, from <= to |
   | Maximum number of recordings | 100 | 1 to 1,000 |

   - An episode matches when it meets all given conditions; both ends of a range are included. With a `recording` part without conditions every episode matches; no part and `null` both mean no recording.
   - The path is compared exactly, without rounding: 3 steps on a shortest path of 2 match "to 1.5". The choice while the series runs and the later number of matching results follow the same rule.
   - The path condition matches only won episodes; together with the outcome *turn limit reached* it is an error (400).
   - The settings belong to the series, stay the same when it is resumed and are part of its answer in the API.
5. **Recording.**
   - A matching episode is recorded with its initial state and all its steps, until the series has its maximum number. An episode takes one of the places at the moment its result joins the results that wait to be saved, one after another; episodes that end at the same moment can come in any order. So with several threads the choice can differ between two runs; what is recorded for an episode number does not. An episode that comes too late is saved without a recording, like any other.
   - A recording is saved in the same transaction as the result of its episode: there is never one without the other, and a crash loses both or none. The maximum is for the recordings that the series has now, saved or waiting, over all its runs, and is never exceeded. When unsaved results are dropped, their places are free again: before a series runs on, its saved recordings are counted.
   - Failed and cancelled episodes are not recorded.
   - Steps are kept in memory only while the series can still record, and only for episodes in progress and recordings waiting to be saved. In addition to the rules of spec 0007, whichever comes first, a save starts when the waiting recordings reach 16 MB (their JSON in UTF-8, before the database compresses it); when 16 MB more wait during a save, no new episode starts. This starts and pauses work, it is not a hard limit of memory: a recording is never split or refused for its size, and the episodes already running still end and add theirs, at most one per thread. The writer never waits for running episodes, and stop, cancel and shutdown work during a pause.
   - There is no special rule for long episodes.
6. **Format of a recording.** One row per recording. In columns: series, episode number, format version, time of saving. The body is `jsonb`, with readable names:

   ```json
   {
     "initialState": { "width": 3, "height": 2, "objects": [
       { "id": 1, "kind": "actor", "x": 0, "y": 0 },
       { "id": 2, "kind": "exit", "x": 2, "y": 0 },
       { "id": 3, "kind": "block", "x": 1, "y": 1 }] },
     "steps": [
       { "number": 1, "turn": 1, "actor": 1, "action": "right", "result": "moved", "changes": [{ "id": 1, "x": 1, "y": 0 }] },
       { "number": 2, "turn": 1, "actor": 1, "action": "up", "result": "blocked", "changes": [] },
       { "number": 3, "turn": 1, "actor": 1, "action": "right", "result": "moved", "changes": [{ "id": 1, "x": 2, "y": 0 }] }]
   }
   ```

   - A step holds only the changes, never the whole map. The state after any step is the initial state plus the changes up to it (requirement 10 of spec 0004). Viewing never asks a brain and never runs the rules.
   - This feature writes version 1. Whoever changes the format raises the version and keeps the reading of all earlier ones; the API always answers in the current form. The same holds for the ready map that a series keeps (requirement 7), which has its own version.
   - A recording that cannot be read (unknown version, a missing field, step numbers other than 1, 2, 3..., a change of an unknown object) is an error with its own code (500) and an `Error` in the log, when it is viewed and when a series is started from it; then no series is created. The list and the deletion do not read the body and still work, like all other recordings.
7. **Series from a ready map.** The start of a series has exactly one source of its maps:

   | Source | Given | Every episode gets |
   |---|---|---|
   | Generated (default) | width, height, block share | its own map |
   | Step of a recording | series, episode number, step from 0 (the initial state) to the last one | the same map |
   | JSON | a state in the form of `initialState` | the same map |

   - The requests, without the other settings:

     ```json
     { "episodes": 1000, "width": 10, "height": 10, "blockShare": 20 }
     { "episodes": 1000, "startFrom": { "seriesId": 12, "episode": 345, "step": 40 } }
     { "episodes": 1000, "map": { "width": 3, "height": 2, "objects": [ ... ] } }
     ```
   - Everything else is a normal series: number of episodes (1 for a single game), seed, turns, speed, brain, threads, queue, stop, resume, cancel, statistics, recording. Every episode has its own seed, so the Random brain plays each one differently; a deterministic brain plays all of them alike.
   - The new episodes start fresh, as in spec 0004: only the map is taken from the recording, not its turn, counters, brain or settings.
   - Two sources, or a ready map together with width, height or block share, are an error (400), also when the value given is the default or 0. It counts what is in the request, before defaults are filled in.
   - The rules of spec 0004 for a ready state apply and are checked before the series is accepted; the answer (400) names the problem. So a step after which the actor is on the exit is refused. A missing field of `startFrom` or a negative step is 400; there is no default step. A series, a recording or a step above the last one that does not exist is 404.
   - The series, its own copy of the map with a format version and where it came from are saved in one transaction. When the source is deleted at the same time, the start either succeeds completely or is 404 and creates nothing.
   - If the copy cannot be read when the series starts to run, the series becomes `Failed` with its own reason code, no episode runs and the queue goes on.
   - Deleting the recording or its series changes nothing for it. The API shows where the map came from (series, episode, step, or JSON), also when that no longer exists.
8. **Deleting.** Only the user deletes; nothing is removed automatically.
   - Cancel (spec 0007) also deletes the recordings of the series, in the same transaction.
   - A new command deletes all recordings of a series and keeps its results and figures. It is refused (409) while the series is `Running`. It is one of the commands that take effect one after another with the worker's choice of the next series (spec 0007), so a series never starts to run in the middle of it. With no recordings it changes nothing and is not an error.
   - It frees all places: when the series is resumed, it records matching episodes up to its maximum again. Episodes with a saved result are not run again, so their deleted recordings do not come back.
9. **API.** The rules of spec 0007 for errors, paging and numbers apply.

   | Request | Success |
   |---|---|
   | `POST /api/series` | as before, with the optional parts `recording` and the source of the map |
   | `GET /api/series`, `GET /api/series/{id}` | as before, with recording settings, number of recordings and source of the map (not the map itself) |
   | `GET /api/statistics?seriesId=1&seriesId=2` | 200, figures and *same conditions*; 1 to 10 different ids; an unknown one is 404 |
   | `GET /api/series/{id}/recordings?skip=&take=` | 200, by episode number: number, outcome, turns, steps, blocked steps, shortest path, seed, time of saving; and for the series the number of recordings, the maximum and the number of saved results that match the filter (these two `null` for a series that does not record) |
   | `GET /api/series/{id}/recordings/{number}` | 200, the same values of this one recording and its body in the form of requirement 6; 404 when it does not exist |
   | `DELETE /api/series/{id}/recordings` | 204 |

10. **Existing series** (from feature 0007) get generated maps and no recording; nothing else of them changes. When such a series is resumed, its new results have a shortest path, the old ones stay without.
11. **Logging.** `Information`: recordings of a series were deleted (id, how many, also when there were none; written after the deletion); the message of an accepted series names its source of the map and whether it records. Nothing per recorded episode above `Debug`.
12. **Boundaries.** Simulation owns results, recordings and maps (schema `simulation`, one migration) and offers through its `Contracts/`, calculated by the database, what the figures of requirement 2 need (counts per outcome, sums, medians, smallest and largest values, the sum of the ratios and the number of wins that have one), and what requirement 3 needs to compare. Statistics owns the meaning: rates, averages, comparison, *same conditions*; it asks Simulation through that contract and stores nothing. Its schema from spec 0002 stays empty. Host talks to both. New project: `AiSandBox.Statistics.UnitTests`.
13. **Docs.**
    - `docs/architecture/glossary.md`: recording, recording filter, shortest path, figures, same conditions, ready map.
    - ADR 0002: Statistics asks Simulation through its contract instead of receiving events. ADR 0003: the same with the reason (a copy can differ from the results after a crash), no event bus until a feature needs it, the recording format and the rule for versions; "Statistics consistency", "Step buffer memory" and "Episode recording storage" leave "Still open"; "Event bus semantics" waits for its first user.
    - `docs/architecture/overview.md`: contents of the projects, the flow of a series, what exists after this feature.
    - `.claude/rules/`: `statistics.md`, `simulation.md`, `host-api.md`: the same decisions; `simulation.md` also the rule for format versions.

## Acceptance criteria
The means of spec 0007 apply: own decision services, no fixed delays, database tests in `AiSandBox.IntegrationTests`.

- AC-1 [test]: Given hand-written maps (exit next to the actor, a free grid, a detour around blocks), when an episode runs, then its result has the known shortest path. Given many generated maps, then it equals that of an independent search. A scripted brain that walks a shortest path has steps equal to it. The reference episode of AC-16 of spec 0004 has the shortest path as its only new value; everything else is unchanged.
- AC-2 [test]: Given saved results with hand-calculated figures (an odd and an even number of won episodes, lost ones, blocked steps, one result without a shortest path, sums above 32 bits), when the statistics are read, then every figure of requirement 2 equals the calculated one. Among them: wins with 2 steps on a shortest path of 1 and 10 on 10 give 1.5; 1 of 2 and 0 of 8 blocked steps give 0.1; an even number of wins gives a median with a fraction. When no win has a shortest path, only the path figure is `null`.
- AC-3 [test]: Given a series without results, one with only lost and one with only failed episodes, when the statistics are read, then figures without episodes are `null`, numbers of episodes are 0, the success rate of the second is 0, and nothing fails.
- AC-4 [test]: Given a running series and a batch that is saved while the statistics are being read, then state, counters and figures are all from before the batch or all from after it.
- AC-5 [test]: Given two series that differ in nothing, only in the brain, in one episode setting, in the seed, in the number of episodes, or in the ready map, when they are compared, then *same conditions* is true for the first two pairs and false for the others; two series with an equal ready map and different seeds have the same conditions. Different threads and recording settings change nothing. Equal maps from a recording and from JSON with the objects in another order are the same, also after the source was deleted; another object id, or a generated and a ready map, are not. With three series of which only the third differs it is false, with one it is true. The order of the answer is the order of the request. (The brain is changed in the saved data, because Random is the only one.)
- AC-6 [test]: Given no `recording` part, when a series runs, then it has no recordings. Given an empty one, then the first 100 episodes to finish are recorded.
- AC-7 [test]: Given scripted episodes just inside, on and just outside every limit of the filter, won and lost, when the series runs, then exactly those that meet all conditions are recorded, and the number of matching results is right also above the maximum. Among them is a path of exactly 3 steps for 2 with the limit 1.5.
- AC-8 [test]: Given a maximum of 5, 8 threads and episodes that end at the same moment, when the series runs, then it has exactly 5 recordings and the results of all episodes. Given it is stopped with 3 and resumed, then it ends with 5. Given episodes that the test lets finish in the order 4, 2, 5, 1, 3 and a maximum of 2, then 4 and 2 are recorded.
- AC-9 [test]: Given the real Host and the Random brain, when a recorded episode is read through the API, then its initial state, steps and result equal those of the same episode run directly (spec 0004), and the changes give the state after every step.
- AC-10 [test]: Given a save with recordings that fails, or a stop or a crash before it, when the database is read, then before anything is resumed no recording is without its result, and no matching result is without its recording while places were free. After a resume the maximum is reached and not exceeded, also when the last save was done but reported to the worker as lost.
- AC-11 [test]: Given a held back save and episodes with large recordings, when 16 MB more wait, then no new episode starts, and after the release all are saved. The same with a single recording above 16 MB (the limit is lowered in the test) and with several that cross it at the same moment. A stop and a shutdown during the pause end normally. Given the maximum is reached, then no steps are kept any more.
- AC-12 [test]: Given a version 1 recording stored with the tests as a file, when it is put into the database and read, then the answer equals the expected one. The same for a version 1 ready map. Given an unknown version, a missing field and a gap in the step numbers, then viewing it and starting from it give 500 with the code and one `Error`, no series is created, and the list, the other recordings and the deletion work. Given a queued series whose ready map cannot be read, then it is `Failed` with its reason code and the next series runs.
- AC-13 [test]: Given a recording, when a series of 20 episodes starts from step 0, from a middle step and from the last step of a lost episode, then every episode starts from exactly that state with a fresh turn and counters, and the series ends with 20 results. With the Random brain more than one sequence of actions occurs.
- AC-14 [test]: Given the last step of a won episode, a step that does not exist, an unknown recording, each invalid state of spec 0004 as JSON, a missing or negative step, two sources, or a ready map with the default width or a block share of 0, when a series is started, then the answer is 400 or 404 as requirement 7 says and nothing is saved.
- AC-15 [test]: Given the initial state of a recording taken from the API, when it is sent as JSON, then the series is accepted and runs on an equal map.
- AC-16 [test]: Given a series from a recording that is stopped, when the source series is cancelled and Host is started again, then the series can be resumed, runs on the same map and still shows its source. Given the source is deleted while a series is being started from it, then there is either a complete new series or a 404 and none.
- AC-17 [test]: Given a series with recordings, when it is cancelled, then neither results nor recordings are left. When only its recordings are deleted, then the results and figures are unchanged; while it is `Running` the answer is 409 and nothing changes; a second deletion is 204. Given a deletion and the worker's start of the same series at the same moment, then either all recordings are deleted before it runs or the answer is 409. A deletion that fails changes nothing and logs no success. Given a maximum of 2, two recordings, a stop, the deletion and a resume, then at most two new ones exist, none for the old episode numbers, and the number of matching results counts the old ones too.
- AC-18 [test]: Given each field of `recording` just outside its limits, from > to, or a path condition with *turn limit reached*, when a series is started, then the answer is 400 with the field and nothing is saved. Each limit value is accepted. For statistics 0, 11 and repeated ids are 400, an unknown one 404. The list of recordings has two pages in the order of the numbers, no bodies, and the errors of spec 0007 for `skip` and `take`; an unknown series or recording is 404; a series that does not record has an empty list and `null` for the maximum and the matching results.
- AC-19 [one-off]: Given a Release build and the measurement of AC-25 of spec 0007 (100,000 episodes, one fixed seed, 12 threads or all if there are fewer), when it runs without recording, with a filter that matches nothing and with 1,000 recordings, then the report has the episodes per second and the peak memory of each. The build before this feature and this one run in turn, three times each, on an empty database; without recording the middle speed is at most 5% below the earlier one. The peak memory is also measured with the longest episodes (100x100, 100,000 steps) on all these threads, with recording.
- AC-20 [one-off]: Given a series with 1,000,000 results, about 40% of them won, when its statistics are read through the API, then the whole answer takes less than 2 seconds. The longest possible recording (100x100, 100,000 steps) is saved and read through the API with all its steps and the right last state; the report has times and size.
- AC-21 [one-off]: Given the solution, when it is built and `engineering/check-references.ps1` runs, then there are 0 warnings, 0 errors, no violations and no pending model changes. The migration applies to an empty database and to one with series of feature 0007; a second run applies nothing.
- AC-22 [test]: Given a database of feature 0007 with a completed, a queued and a half finished stopped series, when it is migrated, then their settings, seeds, ids, states, places in the queue and results are unchanged, they have generated maps and no recording. When the stopped one is resumed, then only its missing episodes run, they have a shortest path and the old ones have none, the path figure uses the new wins only, and nothing is recorded.
- AC-23 [test]: Given a series that starts from a recording and one that records, when they are accepted, then the message of each names its source and whether it records; the deletion of recordings logs the id and the number, also 0. No message of a recorded episode is above `Debug`.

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
- None. The user confirmed the proposals of the Architect: *same conditions*, a path condition only for won episodes, no deletion of recordings while the series runs, the size limit of 16 MB (2026-12-21).
