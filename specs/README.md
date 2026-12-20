# Specs

Process: see the [development workflow](../.claude/skills/architect/SKILL.md#flow). Order and status of features: [queue.md](queue.md).

One folder per feature: `NNNN-short-name/` (4-digit id from `queue.md`, kebab-case), created by `/architect`.

| File | Content | Written by |
|---|---|---|
| `spec.md` | Requirements, acceptance criteria, `depends_on`; `status`: `draft` or `approved` | architect + user |
| `plan.md` | Implementation, test and review scope | architect |
| `state.md` | Stage, mode, branch, loop rounds, findings, blocker | architect |
| `reports/` | `spec-review.md`, `implement-<n>.md`, `test-<round>.md`, `review-<round>.md` | architect, subagents |

`runs/` holds batch run summaries. An approved `spec.md` is read-only for Claude (hook `guard-specs`).
