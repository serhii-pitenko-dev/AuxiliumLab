# Test report 0008-results, round 1

Branch `feature/0008-results` at `d7ed0ec`, base commit `04972d2`. Tests are written and not committed; no production code was changed.

## Result
**Failed: one defect, T1-1 (major).** AC-19: without recording, this build is about 5% to 7% slower than the build before the feature; the limit is 5%. The other 22 criteria pass.

| Suite | Tests | Runs | Failed |
|---|---|---|---|
| Simulation.UnitTests | 456 | 5 | 0 |
| Host.UnitTests | 183 | 5 | 0 |
| Statistics.UnitTests | 11 | 5 | 0 |
| Decision.UnitTests | 5 | 5 | 0 |
| IntegrationTests | 71 | 3 | 0 |

Before my tests all suites whose result I saw were green (Simulation 422, Statistics 11, Decision 5, integration 48). There is no regression.

## Coverage
H = Host.UnitTests, I = IntegrationTests, S = Statistics.UnitTests, no letter = Simulation.UnitTests. "(impl)" = test of the implementer that I read and found to verify the criterion.

| AC | Method | Tests or evidence | Result |
|---|---|---|---|
| AC-1 | test | `ShortestPathTests`: known maps (impl), `GeneratedMapHasTheShortestPathOfAnIndependentSearch`; `EpisodeTests.EpisodeOfAnOldSeedHasNotChanged` (H) | pass |
| AC-2 | test | `SeriesFiguresTests.EveryFigureEqualsTheOneCalculatedByHand`, `SumsAbove32BitsAreExact` (I); `CompareSeriesTests` (S, impl) | pass |
| AC-3 | test | `SeriesFiguresTests.FiguresWithoutEpisodesAreNull` (I); `CompareSeriesTests` (S, impl); `ResultsApiTests.StatisticsHaveEveryFigureOrNull` (H, impl) | pass |
| AC-4 | test | `SeriesFiguresTests.RunThatEndsBetweenTheStatementsIsNotSeen`, `BatchThatIsCommittedBeforeTheLastStatementIsNotSeen` (I) | pass |
| AC-5 | test | `CompareSeriesTests` (S, impl); `SeriesFiguresTests.GeneratedMapsAreComparedBySettingsAndSeed`, `ReadyMapsAreComparedByTheirObjects` (I) | pass |
| AC-6 | test | `SeriesRecordingTests.OnlyASeriesWithRecordingSettingsHasRecordings` (impl); `SeriesRecordingChoiceTests.FirstHundredAreRecordedByDefaultAndNoMessageTellsIt` | pass |
| AC-7 | test | `RecordingFilterTests` (impl); `SeriesRecordingChoiceTests.ExactlyTheMatchingEpisodesAreRecorded` (15 filters); `SeriesRecordingsTests.NumberOfMatchingResultsIsCountedByTheDatabase` (I) | pass |
| AC-8 | test | `SeriesRecordingTests`: `MaximumHoldsWhenEpisodesEndAtTheSameMoment`, `ResumedSeriesRecordsUpToItsMaximum`, `PlacesAreTakenInTheOrderInWhichEpisodesEnd` (impl); `SeriesRecordingChoiceTests.MaximumHoldsWhenManyEpisodesEndAtTheSameMoment` (20 rounds, 200 episodes in waves of 8) | pass |
| AC-9 | test | `SeriesResultsTests.RecordedEpisodeCanBeReadPlayedOnAndCounted` (I, impl); `SeriesRecordingsTests.ChangesGiveTheStateAfterEveryStep` (I) | pass |
| AC-10 | test | `MaximumIsReachedAndNotExceededAfterALoss` (impl); `MaximumIsReachedAndNotExceededAfterACrash`; `SeriesRecordingsTests.ResultAndRecordingAreSavedTogetherOrNotAtAll` (I); extra: 5 real kills of Host, see below | pass |
| AC-11 | test | `SeriesRecordingBufferTests`: end of a batch, pause with 1 and 4 threads and one recording above the limit, stop, cancel, shutdown (impl), `LossDuringThePauseEndsTheRunAndAResumeCompletesIt` (new); `RecorderKeepsNoStepsWithoutAFreePlace` (impl) | pass |
| AC-12 | test | `SavedFormatTests`; `RecordingFormatTests` (impl); `SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError`, `SavedReadyMapOfVersion1RunsAndADamagedOneFailsOnlyItsSeries` (I); `UnreadableReadyMapEndsOnlyItsSeriesAndTheQueueGoesOn` (impl); `UnreadableRecordingIsOneErrorInTheLog` (H, impl; counts entries with the exception) | pass |
| AC-13 | test | `SeriesReadyMapTests.EveryEpisodeStartsFromTheStepOfTheRecording` (impl); `SeriesReadyMapsTests.EveryEpisodeStartsFreshFromTheStep` (I); `SeriesResultsTests` (I, impl) | pass |
| AC-14 | test | `SeriesMapsApiTests` (H, impl; also a value equal to a default next to `map` or `startFrom`); `SeriesReadyMapTests` (impl); `SeriesReadyMapsTests.SourceThatIsNotValidSavesNothing`, `InvalidStateAsJsonIsRejectedWithItsProblem` (I) | pass |
| AC-15 | test | `SeriesReadyMapsTests.InitialStateOfAnAnswerIsAcceptedUnchanged` (I, raw JSON text); `SeriesResultsTests` (I, impl) | pass |
| AC-16 | test | `SeriesKeepsItsMapWithoutItsSourceAndOverARestart`, `StartWhileTheSourceIsDeletedIsCompleteOrNotFound` (I); `SeriesDeletionOrderTests` (both orders forced); `StoppedSeriesGoesOnWithItsMapAfterARestart` (impl) | pass |
| AC-17 | test | `DeletedRecordingsLeaveTheResultsAndTheFigures`, `DeletionAtTheMomentOfAStartIsCompleteOrRefused` (I); `SeriesDeletionOrderTests`; `DeletionFreesThePlacesAndKeepsTheResults` (impl) | pass |
| AC-18 | test | `SeriesMapsApiTests`, `ResultsApiTests` (H, impl); `ListHasPagesWithoutBodies`, `EveryLimitOfTheFilterIsSavedAndNothingOutsideIs` (I) | pass |
| AC-19 | one-off | OC-1 | **fail** (T1-1) |
| AC-20 | one-off | OC-2 | pass |
| AC-21 | one-off | OC-3 | pass |
| AC-22 | test | `OldSeriesTests.SeriesOfFeature0007GoOnAfterTheMigration` (I) | pass |
| AC-23 | test | `AcceptedMessageNamesTheSourceAndWhetherItRecords`, `DeletionFreesThePlacesAndKeepsTheResults` (impl); `FirstHundredAreRecordedByDefaultAndNoMessageTellsIt`; `DeletedRecordingsLeaveTheResultsAndTheFigures` (I) | pass |

- **AC-4, how the commit gets between two statements.** The test holds a table lock, so the query waits inside its transaction; `pg_stat_activity` shows the wait. Then the other side commits and the lock is released. One test stops the query at the second statement, one at the last. With `ReadCommitted` instead of `RepeatableRead`, exactly these two tests fail.
- **Do the tests find faults?** In a scratch copy I put in 10 faults, one at a time (isolation level, place taken outside the lock, saved recordings not counted, deletion without the lock of the coordinator, no byte limit, four limits of the filter made strict, one direction missing in the path search). Tests failed for each.
- **Changed reference:** the episode of AC-16 of spec 0004 in `EpisodeTests.cs` got the shortest path 7, calculated by hand. Its other values are unchanged.

## Open findings from earlier rounds
None.

## Defects

### T1-1 (major, production code): a series without recording is more than 5% slower than before
- **Criterion:** AC-19.
- **Steps:** Release builds of `04972d2` and `d7ed0ec`; 100,000 episodes, seed 20261222, 12 threads, default settings, no `recording`; compare the middle episodes per second.
- **Expected:** at most 5% below the base.
- **Actual:** below by more than 5% in five of the seven complete sets, see OC-1. The two sets with the least spread (3 and 4) give 6.9% and 5.3%.
- **How sure:** the branch is slower in every quiet set. The exact size is not sure: the sets give from 0.2% faster to 9.5% slower, and one set is so near the limit that the result depends on how the middle is taken (5.3% by the medians, 4.9% by the median of the pairs).
- **Partial cause, from trial copies:** not writing the column `shortest_path` made the branch 1.5% to 3% faster. Also removing the relation between recording and result from the EF Core model gave about 2% more in one set, but removing the relation alone gave only 0.6%, so its part is not sure. I did not look for the rest.

## OC-1 (AC-19)
i7 with 24 logical processors, own `postgres:18` container, Host as a Release process, 12 threads. Every Host ran a warm-up series first. Every series had 39,448 wins and 60,552 losses, on both builds.

### As the plan says: new database and new Host for every run
Episodes per second. The order was reversed in every second round.

| Set | Build | Runs | Middle | Against base | Peak memory, highest |
|---|---|---|---|---|---|
| A | base | 18501, 16184, 16134 | 16184 | | 301 MB |
| A | branch | 14436, 16221, 16731 | 16221 | +0.2% | 307 MB |
| A | filter matches nothing | 12834, 15941, 12455 | 12834 | -20.7% | 318 MB |
| A | 1,000 recordings | 12910, 13184, 12753 | 12910 | -20.2% | 422 MB |
| B | base | 16126, 17649, 17562, 16163, 18904, 19897, 18142, 18577, 18936, 20708 | 18360 | | 313 MB |
| B | branch | 14641, 15140, 10617, 13339, 17575, 18005, 17513, 17844, 19234, 16793 | 17153 | -6.6% | 339 MB |
| C | base | 24649, 24570, 25006 | 24649 | | 299 MB |
| C | branch | 20375, 22316, 22946 | 22316 | -9.5% | 309 MB |
| C | filter matches nothing | 21810, 21901, 20117 | 21810 | -11.5% | 358 MB |
| C | 1,000 recordings | 17544, 18515, 17519 | 17544 | -28.8% | 431 MB |

In set A the runs of the base alone differ by 15%, so it cannot decide a limit of 5%. An attempt before set A was cut off by my own time limit in the second round and is not counted (first round: base 18208, branch 17068, nothing 16898, 1,000 recordings 12513; second: 1,000 recordings 13446).

### More runs, with less noise
This differs from the plan: the Hosts stay up side by side on one server, and their series run one after another in a changing order. The databases are therefore empty only at the start.

| Set | Rounds | Base, middle | Branch, middle | Against base | Median of the pairs |
|---|---|---|---|---|---|
| 1 | 14 | 20177 and 20374 (two Hosts) | 19563 | -3.0% and -4.0% | -5.1% (first Host) |
| 2 | 30 | 20962 | 19388 | -7.5% | -6.0% |
| 3 | 24 | 29108 | 27093 | -6.9% | -6.9% |
| 4 | 10 | 29390 | 27828 | -5.3% | -4.9% |

In set 1 the two Hosts of the base differ by about 1%, so that is the error of this method. The computer became faster during the afternoon (from about 16,000 to 29,000 episodes per second); I do not know why. Both builds ran in turn, so it changes the comparison little.

<details><summary>Raw numbers (base / branch)</summary>

- Set 1, first base / branch / second base: 15316/17253/18450, 18302/16319/18454, 18433/18188/16559, 19743/18950/19739, 18713/17565/19022, 18467/15387/15281, 19305/20960/18467, 21441/20367/22376, 21711/20670/22594, 21683/20563/22056, 20610/19384/21177, 22497/20367/21654, 21186/19743/21008, 20947/21249/21213
- Set 2: 20012/18968, 21954/19600, 21400/19782, 21848/16562, 15694/15242, 16964/18169, 20665/18776, 20640/18907, 20653/18322, 18744/19264, 20816/19512, 21124/18936, 21570/17538, 16961/16793, 17188/19029, 21400/19566, 21044/19916, 21236/19826, 20509/19763, 20683/19857, 20717/19183, 21349/19015, 20881/19033, 21133/19543, 20846/19736, 21570/23730, 24355/25374, 26596/25681, 27770/26302, 27412/25840
- Set 3: 23849/23057, 28281/26947, 28377/26976, 28927/26802, 28736/27397, 29112/26889, 28860/27034, 29155/27086, 29718/27100, 29002/26867, 29044/27005, 29369/27322, 29377/27510, 29691/27503, 29334/27315, 29283/27390, 28868/27747, 29595/27248, 29104/26889, 29044/27130, 29551/26731, 29189/27027, 29028/27174, 29274/27586
- Set 4: 27293/24390, 29455/28066, 29326/27465, 29291/27956, 29603/27902, 28927/27755, 29577/28098, 29121/27732, 29551/27632, 29516/28177
- Trial copies, middle against the branch: without the column +1.5% (set 1), +3.0% (set 3), +2.4% (set 4); without the relation +0.6% (set 4); without both +4.1% (set 4)

</details>

### Longest episodes (100x100, maxTurns 10,000, speed 10, 12 threads)
The Random brain ended its longest episode after 45,097 steps. For 100,000 steps I used a scratch copy of the branch in which **only the brain was changed**: it never stays and never walks into the exit.

| Run | Episodes | Recordings | Recordings as text | Time | Peak memory |
|---|---|---|---|---|---|
| Random brain, not recorded | 60 | 0 | 0 | 0.3 s | 241 MB |
| Random brain, recorded | 60 | 60 | 274 MB | 7.8 s | 928 MB |
| 100,000 steps, not recorded | 60 | 0 | 0 | 0.5 s | 247 MB |
| 100,000 steps, recorded | 60 | 60 | 681 MB | 19.5 s | 1,607 MB |
| 100,000 steps, recorded | 150 | 150 | 1,704 MB | 48.6 s | 1,849 MB |
| 100,000 steps, filter matches nothing | 60 | 0 | 0 | 0.7 s | 510 MB |

2.5 times as many recordings need 15% more memory. The spec has no limit for this peak, so it is not a defect. For information: 1.8 GB is much more than the 16 MB of a batch and the about 50 MB for its conversion that the plan names. I did not look for the cause.

### Extra check for AC-10: Host killed during a recording series
40,000 episodes, only wins, maximum 1,000; five kills. Each time 1,000 results were saved, with 400, 420, 403, 363 and 401 recordings. No recording was without its result and no win without its recording. The series was Interrupted; after a resume it had 40,000 episodes, 1,000 recordings and 0 failures.

## OC-2 (AC-20)
- **Statistics of 1,000,000 results (400,000 won):** 591, 390, 381, 377, 365 and 386 ms; first request after a start of Host 504 ms. Limit 2 s. The step figures, path ratio and blocked share equal my own SQL.
- **Longest recording (100,000 steps, saved by a run of the copy with the changed brain):** status 200 in 613, 596, 461 and 326 ms; 9.9 MB of JSON, 1.0 MB stored. All 100,000 steps are there. I played the actions again with the rules in a separate script: 0 wrong positions, 19,630 blocked steps as in the summary, last position (13,85). A series that starts from step 100,000 is accepted (201).

## OC-3 (AC-21)
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` | exit code 0, no violations |
| `has-pending-model-changes`, both contexts | no changes |
| Runner, empty database | Simulation 3, Statistics 1 applied; second run 0 and 0 |
| Runner, database of the base commit (3 series, 3,611 results; two completed, one stopped) | Simulation 1, Statistics 0 applied; second run 0 and 0 |
| Old rows before and after | equal (checksum over the old columns) |
| Schema of both databases | equal |

## Environment problems
None.

## Not verified, or only partly
- The longest recording was not made with the brain of the product; it does not reach 100,000 steps.
- The exact size of the loss of speed, and the part of its cause that the trial copies do not explain.
- Races against a real database depend on chance: in one run the deletion came before the start in 5 of 10 rounds, and the start from a source that was being deleted succeeded in 2 of 20. The unit tests force both orders.

## Manual checks for the user
None in the plan.

## Clean-up
My containers, processes and copies of the source are removed; no git worktree was made. The measuring scripts and raw output are still in the session's scratchpad, folder `oc`.
