# Plan: 0012-go-right-brain

Spec: `spec.md` (approved 2026-12-23), cases: `brain-cases.md`. Branch: `feature/0012-go-right-brain` from `batch/2026-12-24-1139`, merged dependencies: none (0011 and 0009 are in the batch branch).

## Decisions
- D-1 **Name and value.** `BrainKind.GoRight = 2`. The list of options, the validators, the forms and the database follow from the enum: no new field, no migration.
- D-2 **Session with several brains.** `DecisionService` creates one decision maker per brain that occurs, for the actors of this brain. With one brain the session passes the batch on as today, so a step of Random costs the same as before. With several, the session gives each brain the observations of its actors in one call and puts the decisions in the order of the observations. A batch can hold only a part of the actors. An unknown brain is refused as today.
- D-3 **Structure in `Domain/`.** `GoRightDecisionMaker` (an `IDecisionMaker`) only finds the state of the actor: one `GoRightActor` per actor with memory, target, previous action and side. The memory is a class of its own (`CellMemory`): grid size, per cell unknown / free / block, the exit, open cells, distances. So the rules of requirement 4 can be read in one method in the order of the spec. Nothing is static or shared between sessions.
- D-4 **What the brain reads.** A cell is a block when one of its visible objects is not passable; the exit by its kind. The size of the grid comes from the first observation. The side is the first `Next(2)` of `Pcg32(seed, actor id)`, the same construction as in `RandomDecisionMaker`, drawn at the start of the session.
- D-5 **Order inside a decision.** First the previous result (blocked: the target cell of the previous move, when it is inside the grid, is a block), then the observation, then the rules. The previous action is kept per actor, so observations of other actors in between change nothing.
- D-6 **Search.** Breadth-first over remembered free cells in eight directions, own code in Decision. One search from the actor gives what is reachable and the distances for the choice of the target; one from the goal gives the next move. Buffers belong to the actor and are used again; no tuning beyond that (no limit in the spec).
- D-7 **Moves.** `ActorAction` to an offset exists only inside of Simulation (`Movement`, internal). Decision gets its own small table in the order of requirement 4 (right, left, up, down, up-right, down-right, up-left, down-left). It is a rule of this brain, not a copy to be shared.

## New packages, project references, migrations
- None.

## Feasibility checks
| Check (from the spec) | How | Result |
|---|---|---|
| None: the rules were checked with throwaway programs before the approval | - | - |

## Integrations
| Integration | Protocol | Contract (.proto file / endpoint) |
|---|---|---|
| None | - | - |

## Implementation tasks (implementer)
| Id | Context / layer | Task | Files | Read first | Serves | Depends on |
|---|---|---|---|---|---|---|
| T-1 | Simulation Contracts; Decision, Application | `BrainKind.GoRight`; the session with several brains (D-2) | `BrainKind.cs`, `DecisionService.cs`, `EpisodeDecisions.cs` | `DecisionSetup.cs`, `IEpisodeDecisions.cs` | AC-6, AC-7 | - |
| T-2 | Decision, Domain | The brain (D-3 to D-7) with unit tests on the 26 cases | `Domain/GoRightDecisionMaker.cs`, `GoRightActor.cs`, `CellMemory.cs`; the parser of `brain-cases.md` in `tests/Shared` reads the file of the spec itself (linked, not copied) | requirements 2 to 6, `brain-cases.md`, `Observation.cs`, `VisibleCell.cs`, `Pcg32.cs` | AC-1, AC-5 | T-1 |
| T-3 | Docs | `overview.md` and `.claude/rules/decision.md`: the second brain and the session with several brains. The glossary already has its terms: check, change nothing that is right | the two files | requirement 9 | requirement 9 | T-2 |

## Test tasks (tester)
| Id | Kind (unit/integration/e2e) | Covers | Notes |
|---|---|---|---|
| TT-1 | unit | AC-1, AC-5 | Whole engine and real Decision (Host tests have both), speeds 1 and 3 |
| TT-2 | unit | AC-2, AC-3 | About 2.5 million short episodes: run them in parallel, build each state once per layout, and use the time of one core minute as a guide. When the full engine is too slow for a unit test, say so with the time instead of testing fewer layouts |
| TT-3 | unit | AC-4, AC-6, AC-7, AC-13 | AC-6 only in the tests of Decision |
| TT-4 | integration, unit (bUnit) | AC-8, AC-9, AC-10 | The brain has really played: compare with the shortest path and with B-06 |

## One-off checks
| Id | Covers | Run by (tester / Architect for UI or subagents) | Command or steps | Expected |
|---|---|---|---|---|
| OC-1 | AC-11 | Architect, last step of the test round, announced to the user | Release Host on the Compose database; two series of 10,000 episodes with the defaults and series seed 11, first `Random`, then `GoRight`, then both again; default threads, no recordings. Read won, lost, failed, the path figure and `ended - firstStarted` from the API | GoRight: 10,000 won, 0 lost, 0 failed, path figure 1.13 to 1.16. The times are only recorded, no limit |

The processor load before OC-1 is checked for one minute. Above 10% the figures of the episodes still count, because they do not depend on the time; only the times are marked as measured on a busy computer.

## Manual checks (user)
| Covers | Steps | Expected |
|---|---|---|
| AC-12 | *Run*, 20x20, 30% blocks, default radius, brain GoRight, seeds 1, 2 and 3; play each one | The way of the actor is easy to follow and looks sensible |

## Review focus (reviewer)
- The rules in the order of requirement 4, the kept target (rule 2) and the change of the side (requirement 5, step 2).
- The previous result is applied before the observation, and only to the actor it belongs to.
- No knowledge that the brain must not have: nothing about cells that are not in an observation, no assumption where the exit is.
- One random number per actor; nothing shared between sessions; no change of the sequence of Random.
- Decision uses only `Contracts/` of Simulation and `SharedKernel` (ADR 0002).

## Risks
- A small difference in a tie rule gives other steps on few maps only: the 26 cases were made for this. The code follows them, not the other way round.
