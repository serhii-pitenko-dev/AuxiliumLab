# Test report 0008-results, round 2

Branch `feature/0008-results` at `28809ed`, base commit `04972d2`. The new tests are written and not committed; no production code was changed.

## Result
**Passed. TD-1 (T1-1) is fixed, and there are no new defects.** Without recording, this build is 14% to 17% faster than the base commit in my own measurements; the limit was 5% slower.

| Suite | Tests | Runs | Failed |
|---|---|---|---|
| Simulation.UnitTests | 456 | 1 | 0 |
| Host.UnitTests | 183 | 1 | 0 |
| Statistics.UnitTests | 11 | 1 | 0 |
| Decision.UnitTests | 5 | 1 | 0 |
| IntegrationTests | 81 (71 old, 10 new) | 3 | 0 |

## Coverage
Only what this round checked. The other criteria keep the result of `test-1.md`; all their tests passed again.

| AC | Method | Evidence | Result |
|---|---|---|---|
| AC-19 | one-off | OC-1 below; guarded by `SeriesSavePreparationTests` | pass |
| AC-21 | one-off | OC-3 below; the migration part was not repeated, no migration has changed | pass |

## Open findings from earlier rounds
| Id | Result |
|---|---|
| TD-1 (T1-1) | fixed |

## OC-1 (AC-19)
Own Release builds of both commits, own `postgres:18` container, 100,000 episodes, seed 20261222, 12 threads, default settings. Every series had 39,448 wins and 60,552 losses on both builds. "Peak" is the peak working set of Host.

### Without recording: Hosts side by side, 24 rounds
Two Hosts of each build on one server, series in turn, changing order.

| Host | Middle, episodes/s | Against the first base Host | Median of the pairs | Worst pair | Peak |
|---|---|---|---|---|---|
| base, first | 18,900 | | | | 311 MB |
| branch, first | 21,466 | +13.6% | +15.0% | -1.1% | 320 MB |
| base, second | 18,864 | -0.2% | -1.4% | -8.6% | 319 MB |
| branch, second | 21,975 | +16.3% | +17.3% | +3.6% | 320 MB |

- Both Hosts of a build together: 18,897 and 21,754, so +15.1%. In every round the two branch Hosts together were faster than the two base Hosts, by at least 5.1%.
- The computer was slower and less steady than in round 1: 16,000 to 20,000 for the base until round 20, then about 27,000. I do not know why. Two Hosts of the same build differ by 0.2% (base) and 2.4% (branch) in the middle, but by much more in single rounds. So the gain is certain, its exact size is not.

### All modes: 8 rounds, same method

| Host | Middle, episodes/s | Against base | Peak |
|---|---|---|---|
| base, without recording | 27,017 | | 309 MB |
| branch, without recording | 31,590 | +16.9% | 318 MB |
| branch, filter matches nothing | 31,587 | +16.9% | 317 MB |
| branch, 1,000 recordings | 24,543 | -9.2% | 565 MB |

The criterion has no limit for the last two rows. The 565 MB are after 9 series in one Host; in round 1, with a new Host for every series, it was at most 431 MB.

### As the plan says: new database and new Host for every run, 3 rounds

| Build | Runs | Middle | Against base | Highest peak |
|---|---|---|---|---|
| base | 20153, 21427, 21155 | 21,155 | | 305 MB |
| branch | 24450, 19826, 21400 | 21,400 | +1.2% | 307 MB |

It passes too, but three runs that differ by up to 23% say little about the size.

<details><summary>Raw numbers, episodes per second</summary>

- 24 rounds, base / branch / base / branch: 16835/20695/16829/19716, 19956/20661/19380/20674, 20161/20084/20247/23912, 16353/18218/16319/23430, 18529/20276/18650/20960, 18218/21978/18904/23436, 17203/24956/19650/21763, 20547/24284/20092/23685, 20149/22311/19142/21413, 18911/21744/18047/20547, 18776/21538/18298/21331, 19436/22462/18146/24225, 19357/24510/17702/21482, 19505/20367/18152/24704, 17879/20088/17683/20956, 17734/21128/19161/21768, 18195/20084/18825/25038, 18790/18577/18185/20799, 14639/19459/16003/17036, 18889/21395/21763/22183, 20317/26309/25387/33256, 27563/31817/25687/34083, 26954/30989/26504/31756, 27832/33179/27189/30404
- 8 rounds, base / branch / filter matches nothing / 1,000 recordings: 21959/26918/28960/21829, 26781/30979/31348/24582, 27778/32123/31867/24716, 27352/30239/32031/24504, 26738/31949/31827/24444, 26838/31230/30960/24349, 27196/32289/31289/24814, 27510/32175/32258/25107

</details>

## New tests
`tests/AiSandBox.IntegrationTests/SeriesSavePreparationTests.cs`, 10 cases of 2 to 4 seconds. `SeriesScenario.StartAsync` got the option `oneConnection`: Host then has a pool of one connection.

**How they see the preparation.** A trigger on `episode_results` runs inside the connection that saves and notes from `pg_prepared_statements` how often the statement of this INSERT was used. The clock of Host stands still, so saves start only at 1,000 results or at the end of a series, never because of the time.

- `ResultsAreSavedWithOneStatementThatStaysPrepared`: 2,500 results in three saves. Every INSERT is prepared, and one counter goes on from save to save, so the statement was prepared only once.
- `FailedSaveDoesNoHarmToLaterSaves` (9 cases): a save of 1,000 results fails, then the series is resumed and a second one of 3,000 episodes runs, all on the same pool. Checked: nothing of the failed save is in the database, no result is missing afterwards, the number of won and lost episodes is right, the database is lost only once, and all later saves are prepared.

| The save | while its statement is prepared for the first time | at its 500th result, first save | at its 500th result, statement already in use |
|---|---|---|---|
| is rejected by the database | pass | pass | pass, same connection goes on |
| is cancelled (no answer within 30 s) | pass | pass, same connection went on | pass, same connection went on |
| loses its connection, closed by the server | pass | pass | pass, on a new connection |

A lock holds the save at the wanted place, so the moment does not depend on chance. For the cancelled saves the same connection was seen in my run but is not asserted: the driver may close a connection whose cancellation takes long.

**Do they fail without the preparation?** Yes. In a scratch copy without the interceptor all 10 cases failed, only with "2500 of 2500 (5000 of 5000, 6000 of 6000) results were saved without a prepared statement". Everything else in them had passed before that check.

## OC-3 (AC-21)
| Check | Result |
|---|---|
| `dotnet build AiSandBox.slnx --no-incremental` | 0 warnings, 0 errors |
| `engineering/check-references.ps1` (PowerShell 7) | exit code 0, no violations |
| `has-pending-model-changes`, both contexts | no changes |

## New defects
None.

## Environment problems
None.

## Not verified
- The exact size of the gain, see above.
- The peak memory with the longest episodes was not measured again, as agreed.
- A connection that the server closes while it is idle between two saves. The next use is then the loading of the series, before any preparation.
- Failed saves that also contain recordings. They use the same interceptor; the tests here save results only.
- Prepared statements behind a pooler such as PgBouncer; the project has none.

## Manual checks for the user
None in the plan.

## Clean-up
My containers, processes and copies of the source are removed. The scripts and raw output of this round are in the session's scratchpad, folder `oc/r2`.
