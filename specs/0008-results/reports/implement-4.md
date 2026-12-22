# Implement 4: TD-1 (T1-1), speed without recording

Date: 2026-12-22. **TD-1 is fixed: without recording this build is now 15% to 24% faster than the base commit; before it was 6% slower.** All 726 tests are green. Nothing is committed.

## Files
- New: `src/AiSandBox.Simulation/Infrastructure/SaveBatchPreparation.cs`, an EF Core command interceptor.
- `src/AiSandBox.Simulation/SimulationModule.cs`: registers it.

## Cause
**The save is the bottleneck, not the episodes.** Timers in trial copies of both commits, one series of 100,000 episodes (typical run):

| | Base | Branch |
|---|---|---|
| Whole series | 3.4 s | 3.6 s |
| Saves, one after another | 3.4 s | 3.6 s |
| Saver waits for results | 0.02 s | 0.02 s |
| 12 threads wait for room, together | 11 to 13 s | 15 to 17 s |

So a slower save makes the whole series slower by the same share, and a faster map helps nothing. The save alone, without episodes, went from about 25 to 28 ms per batch (+10%), and its allocations from 11.1 to 13.3 MB (+20%).

What the parts cost (middle against the branch, 10 rounds each):

| Trial | Effect |
|---|---|
| No relation between recording and result in the model | +2% |
| No second path search in `World` | 0% |
| Whole batch in one round trip (`MaxBatchSize` 1,100) | -1% |
| No column `shortest_path` | +1.5% to 3% (tester; my own copy did not start) |

- Column and relation explain most of the loss. Both are required.
- Change tracking (`DetectChanges`) made no clear difference in the save alone. I did not time the subquery, the projection or the wider row of the series one by one; loading the series takes the same time in both builds (about 1.7 ms per save).

## Fix
EF Core sends one INSERT per result, all with the same text, and PostgreSQL parsed and planned each of them again. The interceptor calls `PrepareAsync` of the driver for a save with at least 100 parameters, so this happens once per connection. The time in the database fell from about 2.3 to 1.5 s per series. SQL, batches, transactions, tables and the model stay as they were.

**Why not the documented setting `Max Auto Prepare`:** it is equally fast (+32% against the branch), and the Npgsql documentation names it for O/RMs. But the same page calls it "somewhat experimental", and three open issues describe connections that stay broken in the pool after a failed or cancelled command: [6391](https://github.com/npgsql/npgsql/issues/6391), [6755](https://github.com/npgsql/npgsql/issues/6755), [6803](https://github.com/npgsql/npgsql/issues/6803) (names 11.0.0, our version). Our saves can fail and be cancelled. From the source of Npgsql 11.0.0, explicit preparation does not take these paths. My own test did not reproduce the errors with the setting either.

**Saves after an error** (one pooled connection): after a rejected batch, after 60 cancelled saves, and after the server closed the connection, all of the next 10 saves succeeded, and the counter of the series equalled the number of rows.

## Final comparison
Method of the tester: Hosts side by side on one own `postgres:18` server, series in turn, changing order, 100,000 episodes, 12 threads, Release, no timers.

| Set | Rounds | Base | Branch before | With the fix | Fix against base: medians | Median of the pairs | Worst pair |
|---|---|---|---|---|---|---|---|
| 1 | 24 | 29533 | 27605 (-6.5%) | 33698 | +14.1% | +14.9% | +8.0% |
| 2 | 19 | 27181 | - | 34176 | +25.7% | +23.8% | +19.2% |

- Set 2 was planned with 20 rounds; my time limit cut off the last one.
- In another run two Hosts of the same fixed build differed by 9%. So the size of the gain is not exact; that it is far from the limit is.
- Peak memory in set 1: 322 MB (base), 324 MB (before), 323 MB (fix).

<details><summary>Raw numbers, episodes per second</summary>

- Set 1, base / before / fix: 26192/23906/30166, 29053/27300/33445, 29533/27435/34554, 29709/27816/33681, 29595/27778/34831, 29806/28035/33990, 29895/27886/33501, 29568/27624/33223, 28977/27601/33715, 29061/27435/33278, 29665/27732/34258, 29533/27902/35014, 29949/27293/34037, 29621/27785/34542, 28885/27847/33944, 29674/27609/33647, 29647/27824/32949, 28952/27093/34130, 29028/23674/31348, 29121/28027/33167, 29002/27367/33245, 29621/27533/33223, 29095/27322/34037, 28927/27167/34495
- Set 2, fix / base: 33467/26824, 35920/28760, 36563/29542, 35945/28401, 36657/28986, 36510/29189, 35474/29762, 36010/29283, 36576/29240, 36258/23725, 32723/27056, 32992/26288, 32373/27042, 31888/26219, 34176/27181, 33411/27270, 32051/26652, 31837/26490, 32595/26350

</details>

## Peak memory of 1.8 GB (nothing changed)
Measured for one recording of 100,000 steps (10.4 MB of JSON): the kept steps are 8 MB; writing the JSON allocates 31 to 65 MB (objects for the serializer, its buffer, the result); the text for `jsonb` is 21 MB.

| Holds memory at the worst moment, 12 threads | About (estimate) |
|---|---|
| Host itself, with short episodes | 250 to 300 MB |
| Kept steps, 12 episodes | 100 MB |
| JSON being written on 12 threads at once | 350 MB or more |
| Recordings that wait: the limit of 16 MB is checked before an episode starts, so 12 running ones can still come on top | up to 150 MB |
| Batch being saved (2 recordings), bytes and text | 60 MB |
| Garbage not collected yet: these arrays are above 85 KB, so only a full collection frees them | the rest, 800 MB or more |

150 recordings each time, peak: normal 1,802 MB (twice), 4 threads 1,172 MB, 1 thread 812 MB, GC setting `GCConserveMemory` 1,723 MB, workstation GC 1,463 MB (but it makes a series without recording 23% slower). With a heap limit of 400 or 600 MB the series failed, so a large part is really in use.

**No small change that I tried lowers it much.** Writing only one JSON at a time gave 1,906 and 1,652 MB. Writing the steps straight into a stream, without the objects in between, would save part of the 350 MB and of the garbage; that is a larger change and I did not test it. Fewer threads is the one thing that clearly helps, and it cost no time here: the save limits the speed (48 s with 1, 4 and 12 threads).

## Checks
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | no violations |
| Unit tests | 655 passed |
| `AiSandBox.IntegrationTests`, one run | 71 passed |

My containers are removed and my Hosts have ended. The build copies and raw output are still in the scratchpad, folder `td1`.

## Deviations
None from the plan. No package, no raw SQL, no change of the tables or the model.

## For the architect
- **No test guards the preparation.** Without it everything still works, only slower. The tester could check `pg_prepared_statements` after a save; the plan names no such test, so I wrote none.
- **PgBouncer:** prepared statements need care behind a pooler in transaction mode. The project has none today.
