# Implementation 8: T-17, `BothAtOnce`

T-17 is done in all layers; no mode is refused any more. Build: 0 warnings, 0 errors. Nothing is committed.

**Not checked:** Host and the real trainer together in this mode (OC-2), Host with the scripted trainer over gRPC in this mode (open for (d) in `test-1.md`), the pages in a browser.

## Per layer
- **Trainer**: no change of the program, only tests (requirement 18 below).
- **Integrations.AI**: no change; it already sends 0.
- **Simulation**: `LearningModes.Available` is now `All`, every value of the enum. The domain still refuses a number that is no mode, with a message without "not possible yet". `LearningsPerPhase` is null and refused when given, and 0 is sent: the code of T-16 did this already. The same holds for the proposal, *finished*, the save of the pair and the name `PPO both ...`.
- **Database**: no new column. `Down` of `TrainingPhases` now deletes `learns IN (3, 4)`. `Up` is unchanged, so the fixtures are too.
- **API**: the mode is in the options and is accepted by start and proposal. `learningsPerPhase` with it is 400.
- **UI**: the mode comes from the options. One text changed: under *Stages* the form said that two models learn "one after another", which was wrong here. It now says "both at the same time, in the same games", or "in turns" for the other mode. *Learnings per phase* is neither shown nor sent, also when the user typed a number before changing the mode.

## Requirement 18 for this mode
| Sentence | In the code | Test |
|---|---|---|
| The whole message is taken in first, then checked | `complete_decisions`, then the loop over the sides | exists |
| A side with enough learns from all its completed decisions, before the next actions | own counter per side; `choose_actions` comes after the loop | exists; new: each side in its own rhythm, exact decisions of every learning |
| Both have enough: both learn, the hero first, neither with data of the other | order of the learners, own buffers | exists; new: also at the end of a stage, twice |
| A pending decision goes into a later rollout with its own probability and value | `learn` leaves pending ones untouched, also when the other side learns | new: one that is pending over two learnings of its side and one of the other |
| End of a stage: each side with at least 256 learns once more, fewer are dropped | `min_last_decisions` per side; dropped at the next start | 256 / 255 exists; new: 256 / 256 |
| Weights and optimizer change only in the own learning | - | was compared at every message only for turns, now in every such test |

Nothing was missing in the program.

## Leftovers
Searched the diff of the whole feature in `src`, `ml`, `contracts` and `tests` for texts about later parts, and `src` and `ml` for members without a use. Found and removed: `Available` with its comment, the text "not possible yet", and the two test cases that expected the refusal.

## Tests
| | Result |
|---|---|
| Unit tests: Decision, Host, Integrations.AI, Simulation, Statistics, UI | 92, 522, 62, 1488, 20, 713, all passed |
| `ml/tests` in `aisandbox-trainer:0014` (built again: the tests are in the image) | 36 passed |
| Integration: the five classes that you named | 37 passed |
| `check-references.ps1`, `has-pending-model-changes` | clean |
| `Down` by hand: throwaway PostgreSQL of my own (removed), one training per mode with stage and models | `Down` leaves modes 1 and 2 with their stages and models, and the column is gone; `Up` runs again |

- Most tests of `BothInTurns` now run for both joint modes (`DataRow`): rules, proposal, run with the saved pair and a damaged model (Simulation); settings, errors, answer, proposal (Host); form and page (UI). In the trainer the test over gRPC has both modes.
- Changed because the behavior changed on purpose: `BothAtOnce` with one enemy was expected to be 400. Instead, unknown numbers (0, 5) and the name "4" are refused.

## Deviations
None from the plan.

## Open questions
None that block.
- `Down` has no automatic test: the integration tests start only the runner, which cannot go back. The check by hand is above.
- Your container `aisandbox-oc14-trainer` still runs the image from before my build. The program in both is the same.

## To look at in the browser
1. New training, *Who learns*: `BothAtOnce`. No *Learnings per phase*, no opponent, no threshold; the sentence under *Stages*.
2. From `BothInTurns` with another number of learnings to `BothAtOnce` and back: the field goes and returns with the number.
3. A short training with the real trainer: learnings of both sides grow independently (more for the enemies when there are several), stages *finished*, no line about phases, both models in the lists.
