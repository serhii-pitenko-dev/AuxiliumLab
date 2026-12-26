# State: 0014-enemies

stage: done            # spec | spec-review | preflight | plan | implement | test | review | done
status: waiting for user  # in progress | waiting for user | waiting for external review | parked | complete (only with stage done)
mode: interactive      # interactive | batch
branch: feature/0014-enemies                # feature/NNNN-short-name
from: batch/2026-12-25-1710             # main (plus merged dependency branches) | batch/<yyyy-MM-dd-HHmm>
reviewed commit: bfe558097c1f02f57f7fc704eebe565809419123   # commit of the last complete review; empty before round 1 and after a rebase or a reopened spec
base commit: 45d8f51c29aac46b52837beeda4bc81ca4a02145           # HEAD after the dependency merges; the reviewer diffs against it
test round: 1          # max 6
review round: 1        # max 6
baseline: 2428 passed in 6 projects, all green              # unit tests before the feature, e.g. "128 passed, all green"
updated: 2026-12-26

## Next step
- Only the manual check AC-25 (user) is open. Left: TD-4 (minor)

## Decisions for the spec
Decided by the user, 2026-12-25:
1. The hero loses when it and an enemy are in the same cell. No health or damage "for now".
2. Order: the hero makes all steps of its turn, then every enemy all of its own, one enemy after another.
3. Enemies start in random free cells, by default not nearer than 5 cells to the hero. The distance is a characteristic of the map and can be changed in the settings of runs and trainings.
4. One setting for all enemies (speed, vision, brain), but the architecture must allow groups of enemies later.
5. Enemies have the brains Random, a chaser and a trained model.
6. Everything is in this one spec, also the training: the result is ready to test, with the enemy, its characteristics and its brains.
7. A training has a choice: only the hero learns, only the enemy learns (the other side plays with a chosen ready brain), or both learn together. The user wants to see how they behave together.
8. When both learn together, the user chooses the mode: in turns (the other side fixed meanwhile), or strictly at the same time. The user wants to test the variants soon, before the token limit is used up.
9. An enemy cannot enter the cell of the exit.
10. Enemies know of each other and of the hero only what each of them sees itself (and remembers); they exchange nothing.
11. Reward. Hero: exit +1, caught -1. Enemy: caught +1 for all enemies, a little more for the one that caught (wish of the user; the Architect set 0.2, 0 switches it off), exit of the hero -1. Both: -1 in sum for the steps of a whole episode. All numbers can be changed in the form. Without the -1 for being caught the hero would learn to give up early.
12. A model knows of an opponent that it does not see now the last seen place with a freshness: 1 when visible, down to 0 in 10 turns, dropped when the cell is seen empty. The same for both sides, also for other enemies.
13. GoRight itself avoids an enemy that it sees, about 2 cells around it (no brain of its own for this). Form of the Architect, stated to the user: all cells up to distance 2 of a visible enemy are closed for its path search and open again when it does not see the enemy; when the exit is within the steps left in the turn, it goes straight there; without enemies it plays exactly as before.
14. When there is no way around the enemy (or the hero is already in the closed zone), GoRight retreats: to the cell farthest from the visible enemies. Accepted weakness: it can go to and fro until the turn limit. To be solved in the code: `CellMemory` takes everything not passable for a block and keeps it until the cell is seen again, so an enemy that has left would close the way.
15. The map always shows both areas: the light blue one of the hero on top, under it the light red one of all enemies; where they overlap the colours mix. So the user sees whether the hero is in the sight of an enemy. Form of the Architect, stated to the user: a switch for each, both on at first. The picture that the user mentioned was not found.
16. The threshold of a stage in a training with enemies is 30% by default. A stage always plays all its episodes, also when the threshold is reached earlier (as today). Reading of the Architect, stated to the user: the stop after two stages in a row below the threshold stays.

Proposals of the Architect, stated to the user, not confirmed:
- The number of enemies is a map setting too, from 0; 0 is the game as before.
- Enemies are placed after the blocks, so a seed gives the same map with and without them; fewer enemies when there is no room.
- The distance is counted in steps with diagonals on an empty map.
- Every actor has its own speed, vision and brain in the engine; the settings have one block for the enemies, later a list of blocks.
- Defaults of an enemy: speed 2, vision 5.
- The chaser goes the shortest way to the hero it sees, then to the cell where it last saw the hero, then moves at random.
- The order of the plan leaves something to test after every step: rules with Random and the chaser; training of one side; both in turns; both at the same time.
- A joint training has no threshold: a stage ends by its number of episodes.
- The models that exist stay playable as the hero, also with enemies, marked as not seeing them; so version 1 of the input stays next to version 2 (`TrainedModelLoader` accepts only one version today).
- UI: enemies are red with a number; the journal shows their steps too, with the filter "only the hero"; the outcome "caught" names the enemy; the statistics count "caught" as its own reason of a loss; the default number of enemies is 0.
- Enemies do not enter blocks or the cell of another enemy (blocked step); they are transparent.

Earlier wish of the user: the visible area of an enemy in a light red tint; the cases of `specs/0009-actor-vision/vision-cases.md` again, with an enemy as the target.

## Open questions
- The rest of the input (the Architect works it out in the draft).

## Findings
| Id | Round | Severity | Summary | Status (open/fixed/minor-left) |
|---|---|---|---|---|
| TD-1 | test 1 | minor | In the tests, older than this feature: concurrency tests of Simulation reach their limit of 30 s when all test projects run at once; `--max-parallel-test-modules 1` is green | fixed |
| TD-2 | test 1 (OC-4) | minor | Player: no space between the position and *Seen by an enemy* ("Enemy 3Seen by an enemy: no"); the class `column-gap-4` does not exist (`PlayerStatus.razor`) | fixed |
| TD-3 | test 1 (OC-4) | minor | Player at 1700 px with enemies: the third switch goes to a line of its own and the map loses a line of height. Fix: *Show enemy vision* stands in the line of *Seen by an enemy* | fixed |
| TD-4 | test 1 (OC-1) | minor | With 50 enemies on 150x100 the player stops for up to 1.7 s when it reads the next 100 steps (1.4 MB): 300 steps at 5 per second take 64.1 s instead of 60. No requirement has a limit for it | minor-left |
| TD-5 | test 1 (OC-2) | minor | Plan, not code: the control task with 20,000 one-step episodes has only 2 learnings, so the model finds the exit in 74.7 and 73.2% (Random 11%), not nearly always. The library alone gives the same shares for the same seeds (38.7 and 38.4% at the end of the training), so the chain is right; with 100,000 episodes 8,999 of 9,000. Number in the plan corrected | fixed |
| RV-1 | review 1 | minor | New training: after a change of the mode and back the locked radius is not the one of the chosen model, and the start is refused | fixed |
| RV-2 | review 1 | minor | Documents and one comment of the DTOs describe the state before the feature | fixed |
| RV-3 | review 1 | minor | *Same conditions* handles a deleted model without an id, which cannot exist | fixed |
| RV-4 | review 1 | minor | Two overloads of `ProposedStages` without a caller in production | fixed |
| RV-5 | review 1 | minor | overview, glossary: one brain, radius and speed for all actors in `StartEpisode` | fixed |

## Manual checks
| AC | Steps | Status (pending/confirmed <date>/failed/waived <date>) |
|---|---|---|
| AC-25 | Run with 3 enemies: watch the episode, switch both areas off and on. Expected: the two areas, their overlap and the actors can be told apart; it is clear whether the hero is seen | pending |

## Blocker
- None.

## Log
- 2026-12-25: created; decisions 1 to 6 of the user
- 2026-12-25: decision 7: choice of who learns
- 2026-12-25: decision 8: both modes of the joint training
- 2026-12-25: decision 9: the exit is closed for enemies
- 2026-12-25: decisions 10 and 11: no exchange between enemies, the reward
- 2026-12-25: decision 12: freshness of the last seen place
- 2026-12-25: decision 13: GoRight goes around enemies
- 2026-12-25: decision 14: GoRight retreats
- 2026-12-25: decision 15: both areas of vision on the map
- 2026-12-25: decision 16: threshold 30%; all questions answered, draft started
- 2026-12-25: experiment with four modes of training (results in `spec.md`); it added the first stage without enemies and more episodes for enemies; draft written
- 2026-12-25: the user accepted the draft with two changes: up to 50 enemies, the stage without enemies is optional
- 2026-12-25: external review round 1 requested. Written by Claude claude-opus-5-6 (effort of the session not known); review session gpt-6.3-astra, effort high
- 2026-12-25: external review round 1: 15 findings, 14 accepted, 1 partly; spec changed. Comparisons of brains and models dropped (user)
- 2026-12-25: the user wants 0010, 0015 and 0014 approved and then built in one queue
- 2026-12-25: approved by the user
- 2026-12-25: batch run; preflight without FAIL (WARN: ports not configured, no Playwright project)
- 2026-12-25: feasibility checks F1 and F2 confirmed with a throwaway program (`plan.md`); plan written. Reading of the Architect: the test passes after the parts (a) to (d) together are test round 1; every run of the tester after a fix counts as a round of its own
- 2026-12-25: T-1 and T-2 done (reports/implement-1.md); build, references and 2508 unit tests green. Decisions: the Chaser keeps the remembered place while it sees a hero without a way (rule 2 forgets it later); the retreat of GoRight counts the ways of enemies also through the exit, as the spec says "remembered free cells". Some tests of Simulation and UI run into timeouts when all six projects run at once, on the base commit too: run them one after another before calling them red
- 2026-12-25: T-3 to T-5 done (reports/implement-2.md); build, references and 2539 unit tests green; the migration `Enemies` has not run on a database yet (tester)
- 2026-12-25: T-6 to T-8 done (reports/implement-3.md); build, references and 2573 unit tests green. Not checked yet: integration tests, the migration on a database, the browser
- 2026-12-25: parked at stage implement: requirement 27 and AC-21 name a ready map in the forms, which the UI does not have (see Blocker)
- 2026-12-25: the user cleared the blocker: the sentence about a ready map in the forms (requirement 27) and its part of AC-21 are taken out of the spec, commit `df2267a` is the approval of this version. The choice of a ready map in the UI becomes a spec of its own (0016)
- 2026-12-25: goes on upon the word of the user on the branch as it is: the run with 0010 and 0015 is not accepted yet, so nothing was rebased. When the user accepts the whole run, `main` contains the base commit and nothing has to move; otherwise do Moving a feature to main (stages/batch.md) first
- 2026-12-25: test round 1 started with the pass (a)
- 2026-12-25: paused on the word of the user in the middle of the pass (a). The tester was stopped; its tests are committed unfinished: they build, but no full run and no report `test-1.md` exist, and nobody has checked them against TT-1 to TT-5. Its last words: three red integration tests had old test data and were adapted, the new and changed integration classes were to be run next. The changed value in `SeriesReadyMapsTests` (2 to 3) is the version of the format that does not exist, not a number of episodes. No program or container of the run is left
- 2026-12-26: the user continues; the same tester goes on with the pass (a)
- 2026-12-26: test round 1, pass (a) done (reports/test-1.md): no defect in the product, 2776 tests green one project after another (exit code 0); two runs with all projects at once had 3 timeouts each. Decision: the run one after another has every project and no filter, so it counts for this pass; TD-1 goes to the tester with the pass (b), and the last full run of the feature is made with the plain command
- 2026-12-26: OC-4 for part (a) done in headless Edge: pass, two minor defects of the look (TD-2, TD-3), to be fixed with T-15. T-9 to T-11 are with the implementer; OC-1 waits for a quiet computer
- 2026-12-26: decision of the user, for all models and algorithms: development checks that the program does exactly what the settings say, plus one small control task with a known answer; how well a model learns is explored by the user in the product, a bad result is no defect and holds no feature up. No criterion of this spec asks for a result of a training (AC-23 says so already), so the spec stays; the checks are in `plan.md` after the test tasks. The general rule goes into the workflow on a branch of its own
- 2026-12-26: T-9 to T-11 done (reports/implement-4.md); build, references, 2638 unit tests green, tests of `ml/` 24 green in the image `aisandbox-trainer:0014` (run of the implementer). Rollouts without enemies stay games x steps as in spec 0013 (16,384 with 8 games); "2,048 per learning" in my task was wrong. The random numbers of a training differ from before for the same seed (one learner for all stages); no requirement forbids it
- 2026-12-26: OC-1 passed: slowest of 10 answers 171 ms (limit 1 s). For information: 300 steps on 150x100 at 5 per second without enemies 60.0 s, as in 0015; with 50 enemies 64.1 s (TD-4)
- 2026-12-26: T-12 and T-13 done (reports/implement-5.md); build, references and 2722 unit tests green; the migration `TrainingSides` has not run on a database yet (tester). Reading: the penalty for being caught has no meaning with 0 enemies, so it is refused then (requirement 16)
- 2026-12-26: T-14 and T-15 done, TD-2 and TD-3 fixed (reports/implement-6.md); build, references and 2800 unit tests green. The five decisions of the implementer in its report are accepted; the pass (b) starts
- 2026-12-26: OC-4 for part (b) passed (headless Edge, Host in Release, real trainer, throwaway database): TD-2 and TD-3 are repaired; form with 0 and 2 enemies and for *Enemies*; table of stages with the marks; focus stays after Tab during the proposal; two short trainings (hero with a first stage without enemies: 9 learnings; enemies: 2) end as set, their pages show all settings and rates; a series with both models runs; lists offer only models of the side and lock its radius; joint modes, values without meaning and a model of the wrong side are 400 with their field
- 2026-12-26: pass (b) of test round 1: no defect; plain full run exit 0, 3012 passed, `ml/` 29 passed; TD-1 fixed (threads of the pool in the tests)
- 2026-12-26: T-16 done (reports/implement-7.md), with a migration `TrainingPhases`; build, references and 2861 unit tests green, `ml/` 33
- 2026-12-26: OC-4 for part (c) passed (same way as part (b)): form of `BothInTurns` and back to `Hero`; training of 2 stages with 2 learnings per phase and the real trainer: 18 learnings of each side, both stages *finished*, both models in the lists, six buttons in one line; training too short for the second phase: hero 3 learnings, enemies 0 and no model of the enemies; `BothAtOnce` is 400
- 2026-12-26: pass (c) of test round 1: no defect; plain full run exit 0, 3073 passed, `ml/` 34
- 2026-12-26: T-17 done (reports/implement-8.md); build, references and 2897 unit tests green, `ml/` 36
- 2026-12-26: OC-4 for part (d) passed: form of `BothAtOnce`, change to `BothInTurns` and back keeps the typed number; training with the real trainer (hero 5, enemies 6 learnings, *finished*), a live run with the model of the enemies from its page
- 2026-12-26: pass (d) of test round 1: no defect in the program; AC-23 passed (four trainings, 8 live runs); control task: TD-5; plain full run exit 0, 3118 passed, `ml/` 36
- 2026-12-26: review round 1: approve, RV-1 to RV-5 minor (reports/review-1.md)
- 2026-12-26: RV-1 to RV-5 repaired (code by the implementer, documents by the Architect)
- 2026-12-26: full run on `3011e70`: exit 0, 3120 passed, 0 failed, 0 skipped (`ml/` and `contracts/` are unchanged since pass (d)); done. `spec.md` equals the approved version `df2267a`. The user leaves the time of the merge into `main` to the Architect; AC-25 stays open
