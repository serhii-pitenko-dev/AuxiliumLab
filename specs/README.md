# Specs

Process: see the [development workflow](../.claude/skills/architect/SKILL.md#flow).

One folder per feature: `NNNN-short-name/` (4-digit sequence, kebab-case), created by `/architect`.

| File | Content | Written by |
|---|---|---|
| `spec.md` | Requirements, acceptance criteria, `depends on`; `status: draft | approved` | architect + user |
| `plan.md` | Implementation, test and review scope | architect |
| `state.md` | Stage, mode, branch, loop rounds, findings, blocker | architect |
| `reports/` | `spec-review.md`, `implement-<n>.md`, `test-<round>.md`, `review-<round>.md` | architect, subagents |

`runs/` holds batch run summaries. An approved `spec.md` is read-only for Claude (hook `guard-specs`).

## Queue
Order for `/architect queue`. A feature runs only when its spec is approved and its `depends on` features are done.

| # | Feature | Depends on |
|---|---|---|
| - | (empty) | |
