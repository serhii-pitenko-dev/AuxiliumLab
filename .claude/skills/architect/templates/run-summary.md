# Batch run <yyyy-MM-dd HH:mm>

Requested: <ids in order>. Batch branch: `batch/<yyyy-MM-dd-HHmm>` from `main` at <commit>.

All tests: <passed (n) / failed / not run> on commit <sha>. <Failing tests or the reason.> Accepting the run: <proposed / not proposed>.

| Feature | Result | Branch | Test rounds | Review rounds | Notes |
|---|---|---|---|---|---|
| NNNN-short-name | done / parked / blocked by <id> / not started | feature/... | n | n | ... |

## Parked
- <id>: stage, reason, what you need to decide. Features blocked by it: ...

## External reviews
- <id>: finding ids, answered / no answer (reason), accepted findings in one sentence, `specs/<feature>/reports/external-review.md`.

## Denied actions
- <id>: command (secrets replaced with `<secret>`), why it was needed, effect (skipped / feature parked). To discuss for `templates/batch-permissions.json`.

## Minor findings left
- <id> RV-n: ...

## Needs manual check
- <id> AC-n: how to check.
