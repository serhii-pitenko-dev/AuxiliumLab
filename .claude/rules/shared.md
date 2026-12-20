---
paths:
---
# Shared C# rules

Applies to: all C# code under src/ (glob TBD until solution project names are agreed).

- Nullable reference types on; no `!` suppression without a comment.
- Async all the way; pass `CancellationToken`; no `.Result`/`.Wait()`.
- No new packages without a plan entry.
- Code organization (feature folders, layers or other): TBD (decided in architecture ADR).
- Naming, logging, error handling (exceptions vs result types): TBD (decided in architecture ADR).
