# Stage: plan

Goal: what to implement, test and review, so subagents do not guess.

1. Work on the feature branch created in preflight.
2. Run the feasibility checks the spec lists (documentation or a small experiment in a scratch folder outside `src/` and `tests/`). A failed check is a blocker: the spec goes back to the user (only the user reopens an approved spec).
3. Write `specs/<feature>/plan.md` from `templates/plan.md`:
   - implementation tasks by context and layer (see `docs/architecture/overview.md`) (`T-1`...): files to change, existing files to read first (only what the task needs), acceptance criteria served, dependencies;
   - verification per acceptance criterion, using the method the spec gives it: `test` tasks for the tester, `one-off` checks with who runs them (the tester; the Architect for UI and for a check that needs a subagent, for example an implementer in a scratch copy: the tester cannot start one) and the exact command or steps, `manual` checks with steps for the user;
   - every measurement of speed or memory by the section Measurements below;
   - review focus: risky areas, ADRs that apply;
   - every new package, project reference or migration, named explicitly;
   - every integration with its protocol and contract, chosen per the integration policy ADR. That ADR does not exist yet (see "Still open" in ADR 0003). A protocol that the approved spec names is decided (user decision, 2026-12-24): take it over, do not ask and do not stop. Until the ADR exists, and for any case that neither it nor the spec covers: interactive mode, ask the user; batch mode, blocker.
     An integration is a call across a process boundary to a system this repository does not build: a model service, an external API, a message broker. Not integrations: Web -> Host (our own API, defined by `AiSandBox.Api.Dtos`), a context's own database (ADR 0003), and log or telemetry export configured through standard Serilog or OpenTelemetry settings.
4. Interactive mode: review the plan with the user. When the plan has a measurement, say so in the same message, before the implementation starts: what will be measured, at which point (end of the test round, again after a fix that affects it), about how many minutes, and that the computer must be quiet then. Batch mode: no approval, but nothing outside the spec.
5. Set `state.md` to `implement`, then commit.

## Measurements
Method, number of rounds and deciding rule are fixed in the plan before the first run. The tester owns the measurement. Default for "at most L% slower than the base commit":
- Release builds of both commits, same workload and seed, a warm-up first, nothing else running (no tests, no other agent). Both programs side by side, runs in turn; which one goes first changes in a random, balanced order.
- The user's computer must be quiet (user decision, 2026-12-22). The measurement is therefore a separate, last step of the test round, after all other checks:
  - The user knows about it since the start of the implementation (step 4 above; batch mode: the list before the run). The Architect tells the user again right before it starts: what is measured, about how many minutes, please start nothing on the computer until the message that it is over. Then sends that message.
  - Right before the start the processor load is checked for one minute. Average below 10%: start, without waiting for an answer, the user may be away. Above: do not start; interactive mode, ask the user to close what is running; batch mode, the result is `undecided`.
  - The user says that they used the computer meanwhile: the measurement is void and is repeated. This is not an additional round.
- 12 pairs. For each pair: time of the candidate / time of the base - 1. Sort the 12 values: the third and the tenth enclose the median with about 96% confidence. **Pass**: the tenth is at most L. **Fail**: the third is above L. Otherwise **undecided**.
- No further pairs for the same candidate to turn undecided into a result. A new candidate (a fix) gets a new measurement.
- Trial before the spec is approved: the same with two identical builds, also announced. The third and the tenth value must lie within 40% of L (for 5%: within +-2%). Otherwise make the runs longer or the computer quieter.
- Memory needs its own line: what is measured (peak working set or allocations) and its limit.
- Checked on the numbers of 0008: in the two quiet sets the rule finds the loss in 12 of 13 (overlapping) windows of 12 pairs each and passes the fixed build in all; in the two sets on the busy computer it is undecided. It never passed the slow build. On the busy computer two identical builds gave -3.9% and +4.5%, so the trial would have refused it.

When a task changes a path with such a limit, the implementer runs 3 pairs right after it, to find a large loss early. That decides nothing and is not announced.
