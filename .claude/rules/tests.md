---
paths:
  - "tests/**"
---
# Test rules

- Unit test projects are named `AiSandBox.<Context>.UnitTests` (preflight runs them as the baseline). They test `internal` types through `InternalsVisibleTo` from the context project; integration and Playwright tests live in other projects.
- Test framework: MSTest (decided). Data-driven tests with `[DataRow]`; per-test setup in `[TestInitialize]`, shared setup in `[ClassInitialize]` only when it is expensive and read-only; expected exceptions with `Assert.ThrowsExactly<T>` or `Assert.Throws<T>` (MSTest 4 has no `ThrowsException`; do not use `[ExpectedException]`).
- Integration test database: PostgreSQL (ADR 0003); how it is provisioned (Testcontainers proposed): TBD.
- UI acceptance criteria (pages, user flows): end-to-end tests with Playwright for .NET (`Microsoft.Playwright.MSTest`, test classes derive from `PageTest`), run by `dotnet test`.
- Playwright: one user flow per test. E2E tests live in their own project, never in a `*.UnitTests` project (the preflight baseline must not run them); its name is set in feature 0006.
- App under test and base URL for e2e: TBD.
