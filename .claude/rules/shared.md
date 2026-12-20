---
paths:
---
# Shared C# rules

Applies to: all C# code under src/ (glob TBD until solution project names are agreed).

- Nullable reference types on; no `!` suppression without a comment.
- Async all the way; pass `CancellationToken`; no `.Result`/`.Wait()`.
- Feature-based folders inside each layer.
- No new packages without a plan entry.
- TBD: naming, logging, error-handling conventions.
