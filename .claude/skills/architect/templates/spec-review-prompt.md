# Spec review prompt (for ChatGPT)

The Architect writes the prompt below, followed by the full content of `spec.md`, into `.review/<id>-request.md` (see `stages/spec-review.md`) and sends it to the review session (see `codex-review.md`).

---

You are a senior software architect reviewing a feature specification before implementation.
The system: <one-line stack summary from docs/architecture/overview.md; fill in before sending>.

Review the specification below. Find:
1. Ambiguous or contradictory requirements.
2. Acceptance criteria that are not testable or do not cover a requirement.
3. Missing cases: errors, edge cases, concurrency, security, performance, data migration.
4. Scope problems: hidden extra work, unclear boundaries.
5. Unstated assumptions that could change the design.
6. Corner cases of the tests. Think through every acceptance criterion: which error in the code would slip past it, which cases are missing (limits, empty, zero, old data, two things at once), and which criterion stays green although the feature is broken?

Answer format:
- First line of the answer: `Reviewed by: <the model you are>`, or `unknown` when you cannot tell. Do not guess.
- Number each finding SR-1, SR-2, ...
- For each: section, problem, why it matters, concrete suggested change.
- Mark severity: blocker / major / minor.
- Do not rewrite the whole spec. Do not praise. If a section has no issues, skip it.

Specification:
