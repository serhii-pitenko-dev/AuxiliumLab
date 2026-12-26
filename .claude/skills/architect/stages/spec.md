# Stage: spec

Goal: a spec the user agrees with, ready for external review. Several features may be specced in one session.

1. Read the architecture docs (see Boundaries in SKILL.md).
2. Per feature: take its `<id>` from `specs/queue.md` if it is listed there; otherwise the next free id after the highest in `specs/queue.md`. Folder `specs/<feature>/` (see Feature names in SKILL.md);
   create `specs/<feature>/reports/`, copy `templates/state.md` to `specs/<feature>/state.md`.
3. Discuss with the user: problem, scope, out of scope, constraints, dependencies on other features. Ask, do not guess; one question at a time, with options and a recommendation.
4. Write `specs/<feature>/spec.md` from `templates/spec.md`, `status: draft`. Dependencies on other features go only into `specs/queue.md`, not into the spec.
5. Acceptance criteria must be testable: given / when / then, one behavior each, `AC-1`, `AC-2`..., each with its verification method: `test` (a permanent automated test), `one-off` (checked once by the tester, or by the Architect in a browser for UI until the e2e test project exists (feature 0006); recorded in the test report, nothing permanent added) or `manual` (checked by the user; only what needs their judgment, such as look or usability).
   A limit on speed or memory is what the user accepts, for example "the median is at most 5% slower". It never becomes wider because measuring is imprecise. Before approval try the method on two identical builds (Measurements in `stages/plan.md`); when it is not precise enough for the limit, change the method or agree with the user on another check. Reason: in 0008 measuring a limit of 5% without a fixed method took about 2 of 5 hours.
   Trainings: no criterion about how well or how fast a model learns (last rule of `.claude/rules/ml.md`).
6. Assumptions that can change the design are verified before approval (documentation, or a small experiment); label each `documented (link)` / `verified` / `assumption`. Feasibility checks that need the feature's tools or code go to the plan stage (see `stages/plan.md`).
7. Trial build, only when the spec changes the architecture (a new project, package, framework version, or a new database or other service). Before approval, create empty projects with the same SDK, build settings, packages and references in a scratch folder outside the repository, run `dotnet build`, and for a service check that it starts and accepts a connection. Do not install tools for it; ask the user. Record the result under the assumptions of the spec and delete the folder. A failure is fixed in the spec before it goes to review. Reason: in 0001 two packages required by the approved spec could not be built on .NET 11.
8. Commit the spec folder on `main` whenever you pause or hand the spec to review (`Draft spec <id>`), so the working tree stays clean.
9. Iterate until the user agrees. If the feature is new to the plan, add it to `specs/queue.md` at its place in the order with its dependencies; if its dependencies changed, update them there. Set `state.md` to `spec-review`, then commit.
