# Spec review: 0013-model-training

Reviewer: ChatGPT, carried by the user. Round 1, 2026-12-24. The findings are verbatim.

Reviewed against repository abad000, the architecture overview and glossary, ADRs 0002/0003 and specs 0004, 0005, 0007, 0008, 0009, 0011 and 0012. I independently reproduced both AC-7 seed values from EpisodeSeed.Derive. Library checks and limits are listed below.

## SR-1 — blocker — Changing stages needs an explicit PPO state transition

**§§1, 3, 5, 8, 17 · AC-2, AC-6, AC-8, AC-22.** The default transition changes eight environments to four and 2,048 steps to 3,600. SB3's standard set_env checks that the environment count stays constant [1]. Changing a field alone can leave a buffer or last observation with the old shape. The reported prototype does not specify which learning state survived.

**Change** Define continuity as the same learned actor and critic parameters. State whether optimizer moments and training counters continue or reset. Recreate the stage-specific vector environment and rollout storage, reset episode observations and verify parameter transfer before the next update. Promote this to a pinned-image contract test covering 8 → 4 → 3 → 1 and a change of steps with one game retained. Check the first new-stage policy against the last post-update policy on fixed inputs. A scripted server cannot verify this.

**Decision: accepted.** Checked in the trial image (2.9.2): `set_env` with 4 instead of 8 games is refused, as the finding says. The trial had made a new PPO object per stage and copied the parameters, which the spec did not say. Repeated as its own check through 8, 4, 3, 1 and 1 games with changing sizes of the rollout, also with one game kept: actor and critic give exactly the same numbers for 256 fixed inputs before and after, the optimizer goes on (step 80, 160, 240, 290). Requirement 3 says what goes on and what is made anew; AC-28 is the test in the pinned image.

## SR-2 — blocker — Stage completion is ambiguous at the rollout boundary

**§§1, 3, 5–6, 13 · AC-6–8, AC-14.** Games normally continue through learning, including partial episodes. At a stage change their maps, maximum turns and even game count change. With one-turn episodes ending on stay, 100 requested episodes can yield 16,384 completions in the first rollout. The last 1,000 can reverse the result at episode 100. Resetting immediately at the final vector step may consume seeds for games that never play.

**Change** Count completed episodes through the entire final rollout, ordered by vector step then slot. Compute the threshold from that exact tail before rounding. Finish learning once, persist the post-update model and stage result atomically, then discard unfinished games without inventing terminal losses. Specify whether final unused resets consume episode numbers. Start fresh at the new size. Test overshoot, simultaneous endings, a partial game crossing an ordinary rollout and the exact first seed of the next stage. Show actual versus target counts and cap only the visual bar.

**Decision: accepted.** Requirement 3: the stage ends with the whole rollout, all ended episodes count, the last 1,000 in the order of step, then game, the share is not rounded; result and model are saved together; unfinished episodes are dropped without a result. Requirement 6: a dropped episode has used its number. Requirement 20: full bar, real count. AC-6, AC-7, AC-8 and AC-21 cover the cases of the finding.

## SR-3 — major — The reward example describes a different quantity from PPO's return

**§§4, 7–8 · AC-3, AC-6.** The exit step earns both contributions. With identical undiscounted loss, stay and movement still produce different discounted returns. At the documented default gamma of 0.99 [2], 200 stays cost about −0.433 discounted versus −0.166 for 600 blocked actions. A 600th-action exit bonus has weight about 0.00243. This does not invalidate the specified reward, but equal total penalty does not establish equal learning incentives.

**Change** Call the examples undiscounted sums over consumed movement units. Keep the chosen reward and explicitly document discounting once per decision. Test a stay after a move, exit on the final allowed move, and the maximum horizon with a stated precision. Distinguish the raw reward sent over the wire from the training return.

**Decision: accepted (partly).** The numbers are right, recalculated: -0.433 for 200 stays, -0.166 for 600 blocked steps, 0.0024 for an exit at step 600. Taken: requirement 4 calls the examples plain sums and says that PPO discounts per decision; AC-3 has a tolerance and a move followed by *stay*. The difference works in the wanted direction: standing still costs more, not less. Not taken: a separate name for the reward on the wire, because there is only one reward in the contract; the discounting happens inside the library.

## SR-4 — major — True termination needs an end-to-end adapter test

**§§1, 4, 7 · AC-4, AC-6.** An intrinsic turn limit is a valid termination [3]. Remaining moves in this turn cannot distinguish otherwise equal inputs with one and 100 turns remaining. This leaves the policy partially observed with respect to the horizon. A mistaken timeout flag can cause the learner to value a future that the task excludes.

**Change** Keep the turn limit terminal. Document the intentional missing horizon information, or expose normalized remaining turns consistently in both paths if horizon awareness is desired. In the actual Python adapter test exit and turn limit as terminated, not truncated, with no timeout bootstrap. Distinguish the final observation from the next reset input [4]. An ordinary rollout cut must preserve the ongoing episode. Test different final and reset observations and include the first message with no previous reward.

**Decision: accepted.** The turn limit stays a real end. Requirement 4 says that the model does not know the turns left and that this is on purpose: no brain gets them, and the input is the same in training and in play. AC-6 (Host) and AC-27 (adapter in the real image) test the ends, the last input and the first input of the next episode.

## SR-5 — major — A fixed minibatch does not divide all legal rollouts

**§§5, 8, 19 · AC-2, AC-20.** The default 30×30 rollout contains 5,400 × 3 = 16,200 transitions, leaving 72 after full batches of 256. SB3 documents a warning and smaller final minibatch [2]. At the maximum, one game yields 60,000 steps. At radius 10 the observation buffer alone needs 60,000 × 2,211 × 4 bytes, about 506 MiB for float32, excluding copies and training state. The UI omits steps per game despite §5.

**Change** Retain the formula and explicitly accept short final minibatches. Record n_steps, n_envs, batch_size and actual transitions. Show both calculated quantities and test a non-divisible case. Measure peak container memory and cancellation latency at the maximum in a bounded feasibility run. At the legal upper bound, counters for cumulative steps can exceed 32 bits. Use wide counters end to end.

**Decision: accepted.** The smaller last batch is accepted in the spec with its example. Requirement 8 saves the size of the rollout and the number of games, requirement 19 shows both, requirement 13 has counters of 64 bits. Measured in the trial image: the largest legal rollout (60,000 steps, radius 10) learns in 6.4 s with a peak of 847 MB; the default of 16,384 steps takes 1.2 s and 368 MB. AC-29 repeats it with the real trainer.

## SR-6 — blocker — A shared queue needs a shared transaction and recovery rule

**§§9–13, 21, 23 · AC-9–10, AC-13, AC-25.** Separate series and training IDs or timestamps cannot enforce the saved order of 0007. A resumed Stopped series goes last, while an Interrupted one retains first place. A check of two tables followed by independent claims can start two jobs. Stop all can accidentally release a training between checking the active series and stopping the queued ones.

**Change** Allocate positions from one persisted ordering domain and serialize enqueue, resume, claim, Stop all and cancellation against the same queue state. Commit a claim before external work. Never hold a database transaction through training. Migrate existing positions in order and initialize the next position beyond them. Test both resume rules, simultaneous requests, Stop all with an interrupted head, and migration with queued, stopped and interrupted rows. Show the blocking interrupted series even when nothing runs.

**Decision: accepted.** The code of today calculates the next place as the largest one of the series plus one (`SeriesUnitOfWork.GetEndOfQueueAsync`), so with trainings in a second table two entries could get one place. Requirement 10 now has one sequence of numbers for both, all commands one after another over both, the start saved before work, no long transaction, both rules of resuming and the order of existing series. AC-9 and AC-25 cover them. *Stop all* leaves trainings alone, as before. How the one lock (`SeriesCoordinator`) is extended is for the plan.

## SR-7 — blocker — Cancellation and database loss can leave an obsolete writer

**§§11–13, 17 · AC-10, AC-12–14, AC-23.** A lost acknowledgement of the stage transaction can mean either commit or rollback. A late trainer reply can race deletion or recovery. A process killed during a rollout cannot recover exact unsaved episode counts. A database outage also prevents recording an Engine failed error immediately.

**Change** Bind writes to the active execution identity and Running state. On loss stop dispatch, cancel external work and fence late replies. Reconcile from committed state before admitting more work. Preserve committed completion or deletion, mark only a remaining Running training interrupted, and report last durable counts. Make stage result and model one checkpoint. Acknowledge cancel only after termination and committed deletion. Test both sides of a lost commit acknowledgement, cancel versus completion and late responses after recovery. Keep the previous completed stage when the next checkpoint fails.

**Decision: accepted.** Requirement 12: after a lost database only what is saved counts, and nothing of an ended or deleted training is saved later. Requirement 11: the answer to a cancel comes after the end and the saved deletion. Result and model of a stage are one transaction (requirement 3). AC-10, AC-12 and AC-13 have the lost answer, the race of cancel and completion and the late message.

## SR-8 — major — gRPC cancellation is a signal, not proof learning stopped

**§§12, 17 · F1, AC-10, AC-23–24.** Bidirectional streaming supports the exchange, but gRPC does not preempt application work [5]. Healthy learning may be silent. A stopped container cannot accept the next job without being started. A queued job has no stream to close, and a completed job may already have closed its RPC.

**Change** Define start acknowledgement, slot order, sequence and stage numbers, progress during learning, inactivity versus stalled work, cancellation acknowledgement and trainer readiness. Bound time to release the learner using F1, including Host death during CPU work. Distinguish an occupied healthy trainer from an unavailable service so training B can queue behind A. Test RPC termination only for an active call. Split AC-23 into container stop with explicit restoration, Host restart with surviving trainer, and cancellation with trainer reuse.

**Decision: accepted (partly).** Taken: a sign of life every 30 seconds also while learning, failed after 2 minutes instead of 5; a busy trainer counts as available; the learning from one rollout is not interrupted and its time is measured; AC-23 is split into three cases. Checked in the trial: when Host was killed, the trainer ended the work within a second, twice, and the next training ran in the same container. A cancel in the middle of learning is F1. Not taken: numbers of messages and stages in the contract as a requirement. One gRPC stream keeps the order of its messages; the details of the contract belong to the plan.

## SR-9 — major — Deleting a model breaks live Save and creates reference races

**§§11, 14–16, 22 · AC-11, AC-15, AC-17–18.** Under 0005 §9 Save queues another episode. A live run can outlive deletion but its later Save cannot replay missing weights. A parallel preset insert or queued series can acquire a reference between the blocker check and deletion. Immediate disposal can invalidate an active inference [6].

**Change** Serialize reference acquisition with deletion. Keep a lease for active live inference until its last use. Preserve historical model ID and final name without a cascading dependency on weights. Replay an existing Save result first. For a new Save after deletion define a specific refusal and disable the action. Test both race orders, rename then delete, Failed historical series, all nonterminal states, preset removal and a resumed series loading the original immutable model. Define errors for a missing or damaged model on live start and resume. Specify live start with a database outage when weights cannot be loaded.

**Decision: accepted.** Requirement 11: either the cancel or the new use of the model is refused, never both succeed; a live run plays on and can no longer be saved, with its own code and a disabled button; an earlier save is answered as before. Requirement 15: a damaged model at the start and at a resume, a live run without a database. AC-11 and AC-18 cover them. How long the loaded model is kept in memory is for the plan.

## SR-10 — major — The model artifact lacks a versioned interpretation

**§§7–8, 15–16, 23 · AC-4–5, AC-16–18.** The same tensor length permits different cell order, orientation and action permutations. Best-action parity alone cannot validate probability sampling. The SB3 example exports deterministic actions [7]. The documented default MLP has separate actor and critic paths [2]. At radius 5 the vector has 611 values, so “256 inputs” needs to mean examples.

**Change** Store an encoder and action schema version, radius, tensor names, shapes, dtype and output meaning with each artifact. Specify cell traversal, channel order, initial visited flag, previous blocked reset, the nine indices, logits versus probabilities, normalization and seeded cumulative sampling. Validate finite outputs and dimensions before publication. Test all nine actions, distribution boundaries with fixed draws, malformed artifacts and known vectors from the real exporter. Restrict model size and accepted format. Dispose sessions after their last lease. Cover a non-default radius and keep 0009's radius in Same conditions even when model identity is ignored.

**Decision: accepted (partly).** Taken: order of the cells, groups and actions, version of the input saved with the model, softmax, the way an action is drawn, the check of the received model (requirements 7, 8, 12, 16); 256 *examples of inputs*, a second radius and the borders between the actions (AC-16), the radius in *same conditions* (AC-17). Checked in the trial: 2,000 episodes give exactly the same numbers and actions with 1 and with 8 threads on one loaded model. Not taken: a limit on the size and format of model files. Models come only from our own trainer on this computer, there is no upload.

## SR-11 — major — Retry semantics conflict with trainer availability and uniqueness

**§§14, 19, 22 · AC-15, AC-19.** The first POST commits, the reply is lost, then the trainer goes offline or the training is renamed. Checking readiness or name first returns 503 or 409 despite the successful start. The endpoint omits the 200 replay defined by 0005 §18.

**Change** Resolve an existing training key before new-start checks, return 200 with the same ID and seed and specify current versus original name. Scope keys by operation, enforce uniqueness transactionally and resolve concurrent collisions to the winner. Define key lifetime after deletion, handling of a changed body and retries in the form. Test a lost reply followed by outage, name change and two simultaneous keyed requests.

**Decision: accepted.** Requirement 22: the key is looked up before every other check, 200 with the same id and seed and the current name, also after a rename or with the trainer off. This is how Start series works today (`StartSeriesHandler.FindOrCreateAsync`). A changed body and the retry of the form follow spec 0005, requirement 18; after a cancel the key is free. AC-19 covers them.

## SR-12 — major — Error criteria require data that cannot exist

**§§9, 12–13, 15 · AC-8, AC-12–14, AC-18.** AC-12 requires stage 1 weights even when the trainer was unavailable before stage 1. AC-18 excludes trainings with no finished stage but does not exclude Running with a finished stage. Recovery may have no originating exception TraceId. No wins leaves the average undefined.

**Change** Split pre-stage failure, mid-stage failure with a checkpoint and recovery. Require nullable stage, null average without wins, a recovery log correlation ID and durable counts. Expose a model only after Completed or Failed with a valid checkpoint. Test a Running training with stage 1 saved, failure before the first update, and the second consecutive miss on the last scheduled stage. Define reason precedence there.

**Decision: accepted.** Requirement 12: no stage and no model when it failed before the first stage, the last saved counts, no TraceId for *interrupted*. Requirement 13: `null` without a won episode. Requirement 15: a `Running` training has no model to choose. Requirement 3: the reason is given also when the second missed stage is the last one. AC-8, AC-12, AC-13, AC-14 and AC-18 follow.

## SR-13 — major — Contract dependencies conflict with ADR 0002

**§§7, 17, 23, 25 · F2, AC-25.** ADR 0002 permits Integrations.AI to depend on Simulation.Contracts. §23 also requires Decision.Contracts. Simulation cannot reference Decision to build model input. The public per-episode decision path alone does not specify a synchronized multi-game exchange.

**Change** Explicitly amend the dependency rule in ADR 0006 and the reference checker or place the required ports in the already allowed contract. Show the direction of calls through the shared encoder. Require F2 to demonstrate independently ending slots, cancellation while one slot waits, and an engine exception unblocking all slots using the existing episode loop.

**Decision: accepted.** ADR 0002 allows only `Simulation.Contracts` for `Integrations.AI`. Requirement 23 says that ADR 0006 changes this, and gives the direction of the calls; requirement 25 has `check-references.ps1`. F2 now names games that end at different steps, a cancel while they wait and an exception in one of them.

## SR-14 — minor — Seed separation is stronger than the guarantee

**§6 · AC-7.** XOR separates the derived seed streams for a given episode number. It cannot guarantee that generated maps never coincide. Different action histories can change stage boundaries and therefore map dimensions for the same episode number.

**Change** Assert the two seed vectors and deterministic maps for equal settings, stage and episode number. Compare derived seeds rather than requiring unequal layouts. Include negative seeds and simultaneous slot endings.

**Decision: accepted.** Requirement 6 promises other seeds, not other maps, and the same maps only for the same settings and actions. AC-7 has a negative seed (calculated with our formula) and compares the seeds of episodes 1 to 1,000.

## SR-15 — minor — The API cannot yet drive every stated UI outcome unambiguously

**§§19–22, 24 · AC-11, AC-20–21.** The waiting count and current blocker lack a defined response field on both list types. Series have IDs but no general user-assigned name in the existing contract. The agreed picture is not an executable criterion. An exception tail may contain arbitrary text even in a password-free trainer.

**Change** Define queue position semantics excluding the row itself, blocker kind and ID, preset names and series IDs for 409, and button availability by state and model eligibility. Test waiting behind an interrupted series, empty figures, overshoot, stale model choices and a 4,000-character error tail rendered as plain text. Keep raw trainer details out of generic API errors and notifications.

**Decision: accepted (partly).** Taken: requirement 21 defines the number before an entry and the holder of the queue with kind, id and state in both lists and both single answers; requirement 11 names the ids and names of a 409; requirement 20 has the picture itself and the states of the buttons; the text of an error is plain text and only on the page of the training. AC-21 covers them. Not taken: a name for series. They have none today, the id is used.

## Library verification

Checked official documentation or published source for the specific claims below. SB3 master identified itself as 2.10.0a0. Exact behavior of the requested 2.9.2 image remains an assumption until verified against that image.

1. [SB3 BaseAlgorithm source](https://stable-baselines3.readthedocs.io/en/master/_modules/stable_baselines3/common/base_class.html) — checked the equal environment count assertion in set_env. Cross-stage optimizer transfer is an implementation proposal, not a verified property of the prototype.
2. [PPO defaults](https://stable-baselines3.readthedocs.io/en/master/modules/ppo.html), [PPO source](https://stable-baselines3.readthedocs.io/en/master/_modules/stable_baselines3/ppo/ppo.html), [policy source](https://stable-baselines3.readthedocs.io/en/master/_modules/stable_baselines3/common/policies.html) — checked discount, batch size, buffer calculation, remainder warning and separate default 64/64 MLP branches.
3. [Gymnasium time limits](https://gymnasium.farama.org/tutorials/gymnasium_basics/handling_time_limits/) — checked finite-horizon termination, time representation and bootstrap distinction.
4. [SB3 vector environments](https://stable-baselines3.readthedocs.io/en/master/guide/vec_envs.html) — checked reset observation and terminal_observation semantics. The custom trainer mapping remains unverified.
5. [gRPC streaming](https://grpc.io/docs/what-is-grpc/core-concepts/), [cancellation](https://grpc.io/docs/guides/cancellation/), [deadlines](https://grpc.io/docs/guides/deadlines/) — checked bidirectional streams and application responsibility for stopping work. No assumption of prompt interruption of a CPU update is justified by these documents.
6. [ONNX Runtime C# InferenceSession](https://onnxruntime.ai/docs/api/csharp/api/Microsoft.ML.OnnxRuntime.InferenceSession.html) — checked session disposal. Concurrent inference safety for the selected provider, output stability and latency remain unverified here.
7. [SB3 model export](https://stable-baselines3.readthedocs.io/en/master/guide/export.html) — checked the deterministic policy example. Exact nine-output export, numerical agreement and stochastic replay require repository fixtures.

The supplied package versions, image size, trial builds, parallel training results and timing estimates are author-reported. I did not run Docker, training, migrations or browser tests.

**Recommendation** Resolve the stage transition, rollout boundary, queue ownership and recovery blockers before approval. Keep F1 and F2 as implementation gates.
