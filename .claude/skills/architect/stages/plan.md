# Stage: plan

Goal: what to implement, test and review, so subagents do not guess.

1. Work on the feature branch created in preflight.
2. Run the feasibility checks the spec lists (documentation or a small experiment in a scratch folder outside `src/` and `tests/`). A failed check is a blocker: the spec goes back to the user (only the user reopens an approved spec).
3. Write `specs/<feature>/plan.md` from `templates/plan.md`:
   - implementation tasks by context and layer (see `docs/architecture/overview.md`) (`T-1`...): files to change, existing files to read first (only what the task needs), acceptance criteria served, dependencies;
   - verification per acceptance criterion, using the method the spec gives it: `test` tasks for the tester, `one-off` checks with who runs them (the tester; the Architect for UI and for a check that needs a subagent, for example an implementer in a scratch copy: the tester cannot start one) and the exact command or steps, `manual` checks with steps for the user;
   - a measurement of speed or memory: the method, the number of rounds and the rule that decides, fixed here before the first run. One owner, the tester. When the feature changes a path with a speed limit, also a short check of 3 rounds by the implementer right after the task that changes the path, to find a large loss early; it does not decide the criterion;
   - review focus: risky areas, ADRs that apply;
   - every new package, project reference or migration, named explicitly;
   - every integration with its protocol and contract, chosen per the integration policy ADR. That ADR does not exist yet (see "Still open" in ADR 0003). Until it does, and for any case it does not cover: interactive mode, ask the user; batch mode, blocker.
     An integration is a call across a process boundary to a system this repository does not build: a model service, an external API, a message broker. Not integrations: Web -> Host (our own API, defined by `AiSandBox.Api.Dtos`), a context's own database (ADR 0003), and log or telemetry export configured through standard Serilog or OpenTelemetry settings.
4. Interactive mode: review the plan with the user. Batch mode: no approval, but nothing outside the spec.
5. Set `state.md` to `implement`, then commit.
