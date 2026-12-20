# Specs

One folder per feature: `NNNN-short-name/` (4-digit sequence, kebab-case), created by `/architect`.

| File | Content | Written by |
|---|---|---|
| `spec.md` | Requirements, acceptance criteria; `status: draft | approved` | architect + user |
| `plan.md` | Ordered tasks by layer, test tasks | architect |
| `state.md` | Current stage and next step, for `/architect <id>` | architect |
| `reports/` | `spec-review.md`, `implement-*.md`, `test.md`, `review.md` | architect, subagents |

An approved `spec.md` is read-only for Claude (hook `guard-specs`).
