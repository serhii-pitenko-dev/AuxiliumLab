# Spec review: 0001-solution-skeleton

Reviewer: ChatGPT (rounds 1 and 2, 2026-12-20), exchanged through `.review/0001-*.md`. Findings verbatim; the Architect's decision under each.

## SR-1 — major — Test runner compatibility

**Section** — Requirements 1 and 9, AC-2, A2.

**Problem** — A2 assumes MSTest 4 on Microsoft.Testing.Platform (MTP), but the referenced tests.md specifies the framework without selecting the dotnet test runner mode. AC-2 uses a positional solution path. Both verify-build.ps1 and preflight.ps1 pass positional project paths. Native MTP mode selected in global.json uses --solution and --project. Preflight also parses console output for totals and failed test names.

**Impact** — A successful interactive test run can coexist with a broken hook or misleading baseline. The incompatibility depends on runner mode.

**Change** — Select the runner mode during planning. For native MTP, use `dotnet test --solution AiSandBox.slnx` and `dotnet test --project <path> --no-build`, checking all remaining flags. Include both scripts and tests.md in scope. Demonstrate a passing run with a nonzero test count and a deliberately failing run detected by both scripts. Verify skipped tests against AC-2.

Reference: https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test-mtp

**Decision: accepted (partly).** Verified in the docs: in MTP mode (`global.json` `test.runner`) positional paths are not supported and `--project`/`--solution` are required; VSTest is the default mode ([dotnet test with MTP](https://learn.microsoft.com/dotnet/core/tools/dotnet-test-mtp)). The spec will require one runner mode, chosen in the plan, and the same command form in AC-2, `verify-build.ps1`, `preflight.ps1` and `rules/tests.md`, plus a check that both scripts detect a failing test. Not taken: a separate check of every remaining flag (the plan covers the commands the scripts actually use).

## SR-2 — major — Public DI modules bypass the stated boundary

**Section** — Requirements 2–3, AC-14, requirement 10.

**Problem** — SimulationModule is public. Decision and Statistics can call AddSimulation even though requirement 2 claims the compiler restricts them to Simulation.Contracts. AC-14 confirms the module is accessible.

**Impact** — An unauthorized registration can compile and pass the project reference checker.

**Change** — Specify that internal types are compiler-protected and that only Host may call context registration methods in production. Add a reviewer check for cross-context module use and for Host code consuming Web types. Keep the existing project structure.

**Decision: accepted.** Correct: Decision and Statistics reference the Simulation project, so the public `SimulationModule` is callable from them; the spec's claim that the compiler restricts them to `Contracts/` is too strong. Wording fixed; reviewer checklist gets: `Add<Context>` is called only by Host; Host code uses no Web type.

## SR-3 — major — Missing dependency allowance

**Section** — Requirement 3 and package constraints.

**Problem** — The context module signature exposes IServiceCollection and IConfiguration. Plain SDK class libraries need references supplying these types. The package list omits Microsoft.Extensions.DependencyInjection.Abstractions and Microsoft.Extensions.Configuration.Abstractions.

**Impact** — The implementer may violate the package restriction or introduce an unnecessarily broad framework reference.

**Change** — Explicitly permit these two abstractions in the context projects under central package management. Keep SharedKernel dependency-free.

**Decision: accepted.** A plain class library has neither `IServiceCollection` nor `IConfiguration`; the two `*.Abstractions` packages are the narrowest option (a `FrameworkReference` to ASP.NET Core would be broader). Allowed in the three context projects only, outside `Domain/`.

## SR-4 — major — Exact skeleton versus allowed references

**Section** — Requirements 1, 2 and 8, AC-11 through AC-13.

**Problem** — The checker rejects extra edges and unknown projects. It can accept a missing mandatory edge, a missing project or a project absent from the solution. For example, removing Decision -> Simulation can leave this empty skeleton buildable.

**Impact** — A green checker cannot establish that the specified skeleton was delivered.

**Change** — Keep the durable allowlist separate from the initial required graph. Verify all eight projects, solution membership and exact direct references at acceptance. Add negative cases for a missing edge and an omitted solution member. Future projects should remain optional.

**Decision: accepted (partly).** The point is right: the checker is an allowlist, so a green checker does not prove the skeleton was delivered as specified. Fix: an acceptance criterion that the solution contains exactly the eight projects and each has exactly the references of requirement 2 (checked once by the tester). Not taken: making the checker itself enforce required edges and solution membership. Its job is to stop forbidden references in every later feature; required edges change with each feature, and keeping them in the script would turn it into a second copy of the plan.

## SR-5 — major — Verification after hook retry exhaustion

**Section** — Requirement 8, .claude/hooks/verify-build.ps1 and architect/stages/implement.md.

**Problem** — After three blocked stops the hook lets the implementer stop. The Architect repeats build and unit tests only. A reference violation can survive until review. AC-12 introduces a cycle, so the build can fail before the hook reaches the checker.

**Impact** — The hook integration and retry path can be broken even when standalone checker tests pass.

**Change** — Include the checker in the Architect recheck and subsequent preflight baselines. Test the hook with a buildable forbidden edge such as Decision -> Statistics. Confirm that the hook blocks completion and that the Architect detects the violation after retry exhaustion. Retain AC-12 as a standalone checker test.

**Decision: accepted.** Checked `verify-build.ps1`: after 3 failed checks it lets the implementer stop, and `stages/implement.md` re-runs build and tests only. The checker joins the Architect's recheck and preflight. Right also about AC-12: `Simulation -> Decision` makes a reference cycle, so the build fails before the hook reaches the checker; AC-12 stays a standalone script test and a new criterion tests the hook with a buildable forbidden edge (`Decision -> Statistics`).

**Round 2 (ChatGPT): agree.** "Removing the checker from preflight would leave AC-22 green. Reuse the buildable Decision -> Statistics fixture in a clean disposable checkout and assert a preflight FAIL naming the forbidden edge. A dirty-tree failure alone must not count."

**Decision: accepted.** AC-22 now also runs preflight on the committed fixture in a disposable clone and expects `references: FAIL` naming the edge; preflight gets its own `references` check line (requirement 8).

## SR-6 — major — HTTP pipeline verification

**Section** — Requirements 5, 6 and 9, AC-3 through AC-7.

**Problem** — Direct controller and handler tests cannot establish middleware registration, ordering or actual HTTP serialization. AC-5 and AC-6 can pass with UseExceptionHandler missing.

**Impact** — Real requests can bypass the required error mapping or disclose exception details.

**Change** — Exercise both exception paths through a test host, using test-only throwing actions. Verify status, media type, code, absence of secret and stack trace on 500, and log levels. Include health and fallback routing. If using WebApplicationFactory, explicitly permit Microsoft.AspNetCore.Mvc.Testing and update the project table. A reproducible HTTP smoke test is also acceptable. Do not ship diagnostic throw endpoints.

**Decision: accepted (partly).** Correct: calling the handler directly passes even if `UseExceptionHandler` is never registered. Host tests run through an in-memory test host (`Microsoft.AspNetCore.Mvc.Testing`, allowed), with throwing actions that exist only in the test assembly; they check status, media type, `code`, and no message or stack trace on 500, plus health and routing. They stay in `AiSandBox.Host.UnitTests`: in-memory, no Docker, database or browser, so the hook and the baseline keep running them; `rules/tests.md` says so. Not taken: asserting log levels in tests (low value for the cost; the levels stay a requirement checked by review).

**Round 2 (ChatGPT): agree.** "Requirement 10 and the planned update to tests.md still conflict with its current line 7, which assigns integration tests to other projects. Replace that sentence explicitly."

**Decision: accepted.** Fixed in `.claude/rules/tests.md` on `main` (commit 5bedfd7, workflow fixes): `*.UnitTests` holds everything that runs in-process with no Docker, database, browser or network, including in-memory HTTP tests.

## SR-7 — minor — Undefined test error code

**Section** — Requirement 4 and AC-5.

**Problem** — Code must come from ErrorCodes. AC-5 uses X while the only required constant is Unexpected, reserved for unhandled failures.

**Impact** — It is unclear how a test subclass can supply a distinct valid code.

**Change** — Define the base constructor invariant as a nonblank string, require production subclasses to use ErrorCodes and permit test subclasses to use X. Add a blank-code test.

**Decision: accepted.** `AppException` requires a non-blank code (blank -> `ArgumentException`); production subtypes take codes from `ErrorCodes` (review check); tests may use any non-blank code.

## SR-8 — minor — Reproducible UI failure checks

**Section** — Requirement 7, AC-8 and AC-9.

**Problem** — Host serves both the app and API. Stopping Host before navigation prevents loading the app. Stopping it after the only request completes does not test the failure state.

**Impact** — AC-9 is timing-dependent and does not cover the loading state or duplicate requests.

**Change** — Block only /api/health in browser developer tools before navigation. Delay the response to observe checking, then verify one call per page load. Include non-200, malformed JSON and a 200 response with a different status in the manual checklist.

**Decision: accepted (partly).** Correct that stopping Host cannot test AC-9. The manual check blocks only `/api/health` in the browser's developer tools; a non-200 response is added as a case. Not taken: malformed JSON, artificial delay and request counting for a one-line status page; requirement 7 already says "otherwise unavailable", and automated UI checks come with feature 0006.

## SR-9 — minor — Missing telemetry verification

**Section** — Requirement 5.

**Problem** — No criterion verifies tracing, metrics or the OTLP condition.

**Impact** — Removing all telemetry would leave the listed acceptance criteria unchanged.

**Change** — Verify no exporter is registered when the endpoint is absent. With a configured test receiver, generate a health request and a test-only outgoing HttpClient request and verify traces and metrics. Keep Docker outside the baseline.

**Decision: accepted (partly).** True: no criterion would fail if telemetry were removed. Added: a test-host test that an incoming request creates an ASP.NET Core activity (an `ActivityListener`, no receiver needed), and that Host starts and serves health with the OTLP endpoint unset and with it set to an unreachable address. Not taken: a test OTLP receiver checking exported traces and metrics. That tests the OpenTelemetry library more than our configuration, and needs a receiver this skeleton does not have.

**Round 2 (ChatGPT): disagree.** "AC-19 adds its own ActivityListener. That listener can observe ASP.NET Core activity even if the application's OpenTelemetry registration is removed. [...] Neither check observes the application's metric pipeline or conditional exporter selection. [...] Exercise the production registration path with a test sink or observable registration seam. Demonstrate that removing the trace or metric pipeline fails a check, and that exporter selection differs for absent and configured endpoints. Keep AC-20 as a resilience check."

**Decision: accepted.** ChatGPT is right and my round-1 argument was wrong: an `ActivityListener` sees ASP.NET Core activities whether or not Host registers OpenTelemetry, so AC-19 tested nothing of ours. Now: AC-19 attaches the in-memory exporter (`OpenTelemetry.Exporter.InMemory`, test package) to Host's own registration and expects a request activity and a request-duration metric; AC-24 sends to a local OTLP/HTTP test receiver when the endpoint is configured; AC-25 (one-off) checks that nothing is sent when it is not. AC-20 stays the resilience check. Whether the exporter attaches from the test host is feasibility check F3.

## SR-10 — minor — Generated files remain visible to Git

**Section** — Requirement 1 and repository hygiene.

**Problem** — The current .gitignore contains only .review/. Build and test outputs remain unignored by the repository.

**Impact** — The first build can introduce generated files into the working tree and later commits.

**Change** — Retain .review/ and add bin/, obj/, TestResults/ and .vs/. Verify git status after building and testing a clean checkout.

**Decision: accepted.** Use the standard .NET `.gitignore` (`dotnet new gitignore`) and keep `.review/`; criterion: `git status` is clean after build and test.

## SR-11 — minor — Ambiguous fallback routes

**Section** — Requirement 6, AC-4 and AC-7.

**Problem** — The wording does not settle bare /api, missing static assets such as /missing.js, or client routes containing a dot.

**Impact** — A broad fallback may return HTML with status 200 for a missing script or API route.

**Change** — Define the intended fallback for unmatched GET/HEAD requests. Reserve /api and /api/**, return 404 for missing assets, and state whether dotted client routes are supported. Add representative requests to AC-4 and AC-7.

**Decision: accepted.** Fallback only for GET/HEAD paths without a file extension; `/api` and `/api/**` never fall back (404); a missing asset such as `/missing.js` is 404; client routes with a dot are not supported. Representative requests added to the criteria.

**Round 2 (ChatGPT): disagree.** "Requirement 6 uses a string prefix in one sentence and a path segment in the next. Define the reserved segment as /api and its descendants. Add /apiary as a valid client route and retain the missing-asset cases. Clarify whether the dot restriction concerns the final segment or every segment."

**Decision: accepted.** API paths are defined by the first segment being exactly `api`; `/apiary` and `/a.b/c` are client routes (AC-4); the dot rule applies to the last segment only, which matches ASP.NET Core's `nonfile` route constraint. `GET /api/` added to AC-7.

## SR-12 — major — HEAD cannot return an HTML body (round 2)

- Severity: major
- Section: requirement 6, AC-4, lines 76 and 104.
- Problem: GET and HEAD share an assertion requiring index.html in the response.
- Why it matters: A conforming HEAD response carries no body. A literal test would reject correct HTTP behavior.
- Suggested change: Assert 200 and the client HTML for GET. For HEAD assert 200, corresponding representation metadata such as Content-Type, and an empty body.
- Reference: [RFC 9110 §9.3.2](https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.2).

**Decision: accepted.** Correct per RFC 9110: HEAD returns the GET headers without content. AC-4: HEAD expects 200, the same `Content-Type` as GET, and an empty body.

## SR-13 — major — Reviewer cannot execute the required checker under its own instructions (round 2)

- Severity: major
- Section: requirements 8 and 11, lines 89 and 96, .claude/agents/reviewer.md:13.
- Problem: Reviewer may use Bash only for read-only Git commands. The checker is a PowerShell command.
- Why it matters: Adding the new checklist item alone gives the agent mutually exclusive instructions.
- Suggested change: Permit the exact read-only checker invocation alongside the Git commands, require its result in each review report and reconcile any applicable permission settings. A failed invocation is an incomplete verification.

**Decision: accepted.** Fixed in `.claude/agents/reviewer.md` on `main` (commit 5bedfd7): Bash for read-only git commands and exactly `pwsh -NoProfile -File engineering/check-references.ps1`; the report lists each mechanical check with its result; a failed run makes the review incomplete. The batch permission list gets the same command (requirement 11).

## Wording note on global.json (round 2)

"Requirement 1, line 34 uses "pins" with rollForward: latestFeature. Specify the minimum SDK version and allowed feature-band roll-forward within 11.0. If exact reproducibility is intended, select a stricter policy."

**Decision: accepted.** Requirement 1 now says SDK `11.0.100` or any newer feature band or patch within 11.0. Exact pinning is not wanted: a single developer machine, and SDK patches bring security fixes.

## Architect's own findings (round 2)

Found while re-reading the spec against the documentation; not raised by ChatGPT.
- N-1: CA2016 has default severity suggestion, so `AnalysisMode` Recommended alone may not fail the build on it (AC-17). `.editorconfig` sets it to error.
- N-2: NuGet audit warnings `NU1901`-`NU1904` with warnings as errors break a build that has not changed when an advisory is published; Microsoft recommends `WarningsNotAsErrors` for them. Added to requirement 1.
- N-3: the runner mode was left to the plan, but the hook, preflight and AC-2 depend on it. Fixed now: Microsoft.Testing.Platform in `global.json`; the scripts read the mode from `global.json` (commit 5bedfd7). That MSTest 4 runs on MTP v2 stays assumption A2.
- N-4: every criterion names its verification method (`test`, `one-off`, `manual`); AC-14 (public types by reflection) is one-off, since a permanent test of it would be the architecture test the user decided against.
- N-5: `engineering/check-references.ps1` is the authoritative list of allowed references; `overview.md` explains it (requirement 11).
- N-6: A1 no longer prescribes `Microsoft.AspNetCore.Components.WebAssembly.Server`; the mechanism is a plan choice. Documented for ASP.NET Core 11: `MapStaticAssets` replaces `UseBlazorFrameworkFiles`. Remaining risks are feasibility checks F1 and F2 (the .NET 11 SPA fallback endpoint of standalone WebAssembly projects could swallow `/api` paths).
- N-7: `tests/AiSandBox.Host.UnitTests` and `engineering/` are added to `CLAUDE.md` and `overview.md` (requirement 11).
- The checker moves from `.claude/skills/architect/scripts/` to `engineering/` (ChatGPT's structural recommendation 3): a check that does not depend on Claude, callable by hooks and a future CI. Folder named `engineering/` instead of `eng/` at the user's request: `eng` reads like "English".

## Round 2, Part II: repository audit

ChatGPT also reviewed all Markdown files of the repository. Its text is kept verbatim in the appendix below. Decisions:

| Ids | Decision | Where |
|---|---|---|
| WF-01, WF-02, WF-07, WF-08, AG-02, AG-03, AG-04, AG-05, AG-06, AG-07, AU-02, AU-04, AU-05 (scripts part), DOC-01, DOC-02, DOC-03, DOC-05, DOC-06, DOC-07, DOC-09, DOC-10, DOC-11, DOC-12, DOC-13, DOC-14, AR-09, AR-10 | accepted | fixed on `main`, commit 5bedfd7 (`process/pilot-fixes`) |
| AR-01 | accepted (partly) | marked provisional in `rules/integrations.md` and `overview.md`; the plug-in design itself stays in "Still open" of ADR 0003, before the first AI brain |
| AR-02 .. AR-08 | deferred | "Still open" of ADR 0003, before spec 0004 |
| WF-03, WF-04, WF-05, WF-06, WF-09, AU-01, AU-03 | deferred | "Before the first batch run" in `stages/batch.md`; `/architect queue` is not ready until they are closed |
| AU-05 (test count) | accepted | AC-2: preflight's count must equal the real one |
| Structural 2 (product vision document) | needs user | separate decision |
| Structural 3 (`engineering/` for checks) | accepted (partly) | the reference checker goes to `engineering/`; moving preflight and the hook logic is not needed now |
| Structural 6 (separate ADR indexes, metrics) | rejected for now | four ADRs; no measured need |
| DOC-04 | rejected | `reviewer.md` already reads the overview, glossary and relevant ADRs and checks layer boundaries and ADRs |
| DOC-08 | rejected | checked the bytes: the arrows in `SKILL.md` are UTF-8 `→` (E2 86 92), not U+001A; the review tool displayed them wrongly |
| AG-01 | rejected | the implementer needs web-research in most runs; 30 preloaded lines cost less than a skill call |

### Appendix: Part II verbatim

Snapshot: main at 958ae19 plus the uncommitted 0001 draft, state and review report, and temporary exchange files. The 44 Markdown files include 3 agents, 12 rules, 15 skill/stage/template files, CLAUDE.md, 4 ADRs, 2 architecture documents, 5 specification-related files and 2 exchange files. The response was empty at inspection. All 17 explicit relative Markdown links resolved. Cross-checked settings.json, guard-specs.ps1, verify-build.ps1 and preflight.ps1. Paths below use stages/ and templates/ relative to .claude/skills/architect/. Line numbers describe this snapshot.

#### Overall assessment

Keep the modular monolith, one project per bounded context, lightweight CQRS outside the simulation loop, the Architect in the main session and three specialist subagents. Keep the separate stage files, path-scoped rules and temporary review exchange with decisions preserved in the feature report. A separate policy directory would currently duplicate much of this material.

The main weakness is that several documents describe the happy path correctly but disagree at transitions. A single interrupted run can leave Git, state.md and the queue telling different stories. Fix the pilot path first. Validate unattended execution separately before relying on it.

Subjective readiness ratings out of 10, not measured results: application architecture 8, documentation structure 8, agent responsibilities 9, workflow 7, context management 8, unattended batch 5, automated quality checks 7, document consistency 6. Overall approximately 7.3.

#### Workflow and recovery

**WF-01 — Blocker. Stage updates can invalidate preflight.** stages/spec-review.md:11–13 commits the feature, then sets preflight. stages/plan.md:13 also commits before changing stage. The first transition can leave main dirty and the approved commit pointing to spec-review. An immediate branch switch may carry the modification into the clean-tree check. Write the next stage before committing. In stages/preflight.md:5 keep the base SHA in memory until the clean-tree check finishes. Test both immediate continuation and restart after approval.

**WF-02 — Major. Multiple drafts conflict with a clean checkout.** Architect SKILL.md:20–24,85–89 and stages/spec.md:3 allow several drafts but reserve main commits for approvals and summaries. Uncommitted sibling drafts block batch and preflight. Permit scoped draft commits or isolate drafts in separate worktrees. Only explicit approved status authorizes implementation.

**WF-03 — Blocker for batch. Resume is underspecified.** stages/batch.md:7–9 selects unfinished work and describes starting at preflight. SKILL.md:21 specifies continuation for interactive mode only. Dispatch by stored stage. Preserve the original baseline, base SHA, plan, finding IDs and counters. Separate environment revalidation from initialization. Test a restart during test round 3 and after a report is written but before state is committed.

**WF-04 — Major. Merge conflict prevents ordinary parking.** SKILL.md:81 and stages/batch.md:13–16 expect a commit and branch switch after a blocker. An unresolved dependency merge prevents that. Record the pre-merge SHA and ownership of the operation. Define safe recovery for a workflow-created merge from a clean checkout. If recovery is unsafe, stop with explicit instructions and preserve the worktree.

**WF-05 — Major. Dependent features may lack branches.** stages/batch.md:14 requires parking transitive dependents before they may start. Derive blocked-by-dependency in the queue report for unstarted features and recompute it after the prerequisite is resolved. Avoid changes to unrelated specs on main.

**WF-06 — Major. No explicit unpark transition.** stages/batch.md:7,13 and templates/state.md:3–10. Define who clears a blocker, the resolution evidence, the next stage and which checks repeat. Preserve round history and re-evaluate dependents on resume.

**WF-07 — Major. Done can hide unverified criteria.** stages/test.md:3,9–10, stages/review.md:10–15, reviewer.md:20 and stages/batch.md:19. Decide manual evidence before moving to review. Use pending-manual-verification while any mandatory criterion lacks evidence. Define whether that state blocks dependent work. Reserve done for verified criteria or explicitly approved waivers.

**WF-08 — Major. Environment failures enter code-fix loops.** stages/test.md:9 sends all major and blocker findings to implementation. tester.md:20 treats missing browsers as a blocker. Record category separately from severity. Route implementation defects to Implementer, test defects to Tester, and environment, specification or architecture decisions to Architect. Do not spend a code-fix round on a missing prerequisite.

**WF-09 — Major. Interrupted work can prevent restart.** SKILL.md:24 rejects any dirty checkout in batch. Preserve that default. Document interactive recovery by checking feature branch, last committed state, pending diff and reports with the owner. Never infer ownership of uncommitted edits from branch name alone.

#### Agents and context

**AG-01 — Minor.** implementer.md:4–5 preloads web-research in every run while Tester has the Skill tool. For on-demand use, remove the preload, add Skill to the tool list and retain precise triggers. The current 30-line cost is modest. [Anthropic subagent documentation](https://code.claude.com/docs/en/sub-agents#preload-skills-into-subagents).

**AG-02 — Major.** reviewer.md:3–13 and stages/review.md:7 claim read-only access while Bash remains available. Describe read-only behavior as an instruction unless enforced by tool restrictions. Verify that only intended read operations and the checker are available if strict isolation is required.

**AG-03 — Major.** The new checker contradicts the Git-only restriction. Track the fix once under SR-13.

**AG-04 — Major.** tester.md:19–20 and rules/tests.md:10 require Playwright. Features 0001 and 0005 include UI before 0006 supplies it. Explicitly permit spec-approved manual UI checks until the harness exists. Distinguish a missing prerequisite from intentionally deferred automation.

**AG-05 — Minor.** tester.md:12 calls every newly failing existing test a regression. Treat it as a suspected regression pending reproduction and root-cause analysis. Keep the failure visible until explained.

**AG-06 — Minor.** implementer.md:20–22 and web-research/SKILL.md:9–17 disagree on immediate research versus after a failed attempt and whether local usage suffices. Separate the initial evidence requirement from escalation on repeated failures. Existing usage alone cannot establish official support.

**AG-07 — Minor.** rules/shared.md:3 matches all src/**/*.cs, including Web. Scope backend-only instructions to the relevant projects. Keep only genuinely cross-cutting rules shared.

#### Application architecture

These are design risks for later features. They do not require implementing the runtime in 0001.

**AR-01 — Major before AI integration.** rules/decision.md:9, rules/integrations.md:9, overview.md:24–35 and ADR 0003:77. Integrations.AI cannot implement an internal Decision.Domain.IDecisionMaker with only Simulation and SharedKernel references. The ADR acknowledges an open decision while the rules prescribe an impossible implementation. Mark it provisional. One option is to keep AiDecisionMaker in Decision and define a public inference port in Decision.Contracts, with an external adapter implementing that port. Update the graph and dependency checker together if adopted.

**AR-02 — Major.** ADR 0002:21, ADR 0003:43,66, simulation.md:14 and glossary.md:15 overpromise identical reruns from a seed. Distinguish recorded replay, deterministic rerun and crash recovery. Specify environment and model versions, configuration, RNG algorithm, ordering and provider determinism. A nondeterministic provider may require recorded actions or deltas.

**AR-03 — Major.** overview.md:62,87–88 and statistics.md:8–12 leave a crash window between EpisodeCompleted and durable completion. Statistics may count a rerun twice. Reversing the operations can lose an event. Define a stable episode identity, idempotent application of results and a way to redeliver or reconcile missing results through approved boundaries. Consider an outbox only if needed. Test a crash on each side of persistence.

**AR-04 — Major.** overview.md:60–75 and ADR 0003:42–44 do not say when a series becomes durable. Persist the accepted job, setup and seed before acknowledging its ID. Verify recovery after a crash before the first episode finishes.

**AR-05 — Major.** ADR 0002:28, ADR 0003:30,41–46 and host-api.md:12–16. Distinguish user cancellation, shutdown and unexpected failure. Define Queued -> Running -> Completed, Running -> Cancelling -> Cancelled, failure and interruption paths. Never restart a user-cancelled series automatically. Define races between cancellation and completion.

**AR-06 — Major.** ADR 0003:37–39 only requires a thread-safe bus. Define per-episode ordering, whether publishers wait, subscriber failure handling, queue bounds and backpressure. A disconnected SignalR client should not invalidate durable results. Specify how a Statistics failure is recovered.

**AR-07 — Major performance risk.** simulation.md:13, host-api.md:13 and overview.md:80–87. At 100,000 episodes of 1,000 steps, per-step fan-out can mean 100 million events. Separate simulation stepping from UI progress. Support step-level visual updates, aggregated batch progress, periodic training metrics and selective recording. Clarify which events Statistics actually needs and benchmark with no UI connected.

**AR-08 — Major resource risk.** ADR 0003:44 and simulation.md:15 buffer steps until a save condition is known. At 32 concurrent episodes, 10,000 steps and an illustrative 50 KB per step, buffers alone approach 16 GB. Define limits, an off path with no recording buffer, compact deltas and a policy for oversized recordings. Consider spill-to-disk only after measurement.

**AR-09 — Minor.** ADR 0004:13–14 and application.md:9–12 place use-case models in two locations. Declare public input and result types once in Contracts/. Keep internal-only models beside their handler. Require a clear reason for additional mappings.

**AR-10 — Minor.** ADR 0004:11 and application.md:10 require every command to load an aggregate. Make this the usual update path. Creation, queuing and cancellation may have different consistency boundaries. Preserve the restriction on returning read models.

#### Automated verification

**AU-01 — Major.** ADR 0001:17, CLAUDE.md:28, settings.json and guard-specs.ps1. The hook checks selected editing tools and the first 20 lines. It cannot guarantee immutable specs across all write paths. Preserve the early guard and compare the approved spec with its approved Git blob before completion. Define how an owner-authorized reopening establishes a new baseline.

**AU-02 — Major.** stages/preflight.md:6–12 and preflight.ps1 unconditionally require Docker, even for 0001 which excludes it. Derive required checks from the task or a small prerequisites list. Skip irrelevant checks explicitly.

**AU-03 — Major for automation.** preflight.ps1 always exits 0 even after FAIL. Keep human-readable diagnostics and return distinct success, prerequisite failure and script failure codes. Update callers and stage instructions together. Test missing executables as well as unreachable services.

**AU-04 — Major for 0001.** Only SDK 10.0.402 was listed on the review machine. The draft requires .NET 11 before preflight. With no solution, the current script can skip build verification without testing SDK availability. Check for a compatible SDK independently, including before global.json exists.

**AU-05 — Major.** preflight.ps1:81–95 can report green with zero tests if console parsing fails. Distinguish no projects yet, zero discovered, unknown count and genuine success. Verify against the chosen runner and AC-2. Keep the empty-repository exception explicit.

#### Documentation consistency

| ID | Location | Correction |
|---|---|---|
| DOC-01 | CLAUDE.md:10, ADR 0003:76, ml.md:8 | Label Python as proposed until the training stack is approved. |
| DOC-02 | CLAUDE.md:14, overview.md:26, ADR 0003:75–78 | Describe gRPC as a candidate for remote inference while local ONNX remains open. |
| DOC-03 | ADR 0002:47–53 | Annotate historical open items resolved by ADR 0003. Preserve the decision history. |
| DOC-04 | Architect SKILL.md:60, reviewer.md:12–16 | Include applicable ADRs and architecture in Reviewer's evaluation scope. |
| DOC-05 | Architect SKILL.md:85–95, glossary.md:3 | A same-change glossary edit conflicts with specs-only main commits. Schedule it in the feature branch or explicitly permit a scoped exception. |
| DOC-06 | templates/spec.md:23, 0001 spec.md:130 | Separate assumptions that affect approval from feasibility checks deferred to planning. Define what happens when a check fails. |
| DOC-07 | stages/spec-review.md:8, reports/spec-review.md:141 | Add accepted (partly) to the decision vocabulary and record the accepted and declined portions. |
| DOC-08 | Architect SKILL.md:48,54–56 | Replace embedded U+001A control characters with readable arrows or words. |
| DOC-09 | templates/state.md:3–4, stages/review.md:13 | Define the status paired with stage done. Avoid done plus in progress. |
| DOC-10 | templates/plan.md:21–24 | Add manual verification with owner and evidence, alongside automated test kinds. |
| DOC-11 | stages/plan.md:11 | Define integration. Clarify whether first-party Web-to-Host HTTP and telemetry export trigger the pending protocol ADR. |
| DOC-12 | overview.md:100, shared.md:10 | State explicitly that SharedKernel is an allowed internal project dependency. |
| DOC-13 | ADR 0003:45, glossary.md:13 | Use non-resumable for interrupted training. Define cancellation separately. |
| DOC-14 | CLAUDE.md:1, overview.md:6 | Explain the relationship between the AuxiliumLab repository and the AiSandBox product. |

#### Structural recommendations and sequencing

1. **Before the 0001 pilot:** repair approval/commit order, SDK and Docker preflight, manual UI verification and Reviewer permissions. Resolve the Part I findings. Exercise approval -> clean checkout -> preflight -> implementation -> test -> review once interactively.
2. **Preserve product direction:** add or restore a concise docs/PRODUCT_VISION.md. Separate today's grid experiment from future environments, third-party game adapters, AI providers, model version comparison, training, batch evaluation and recorded replay. Future goals are not commitments to build them in the skeleton.
3. **Keep checks reusable:** consider eng/preflight.ps1, eng/verify.ps1 and eng/check-references.ps1 for tool-independent checks. Claude hooks can call them. Avoid duplicating verification logic across agents and future CI. Prefer deterministic checks for mechanical constraints. Keep judgment-heavy review with Reviewer.
4. **Before 0004:** settle series durability, retries, cancellation, statistics consistency, event delivery and memory limits. Demonstrate recovery with failure injection and benchmark headless execution.
5. **Before unattended batch:** exercise dirty-checkout recovery, merge conflicts, parked dependencies, interrupted rounds and unresolved manual checks. Verify that every supported exit has a safe restart path.
6. **Optional after the pilot:** separate process and product ADR indexes if navigation becomes difficult. If measured telemetry is available, record per-stage agent, model, input/output tokens, cache reads/writes, elapsed time, cost, iteration and findings in metrics.jsonl. Leave unavailable fields unknown. Avoid agent-generated estimates presented as actual usage.

## Summary
- Round 1: accepted SR-2, SR-3, SR-5, SR-7, SR-10, SR-11; accepted (partly) SR-1, SR-4, SR-6, SR-8, SR-9; rejected none.
- Round 2: ChatGPT agreed with SR-5 and SR-6 and disputed SR-9 and SR-11; both disputes accepted. New findings SR-12 and SR-13 accepted. Repository audit: see the table above.
