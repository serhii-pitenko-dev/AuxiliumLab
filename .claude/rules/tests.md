---
paths:
---
# Test rules

Applies to: tests/** (glob TBD until solution project names are agreed).

- Unit test projects are named `<Project>.UnitTests` (preflight runs them as the baseline); integration and Playwright tests live in other projects.
- Test framework: MSTest (decided). Data-driven tests with `[DataRow]`; per-test setup in `[TestInitialize]`, shared setup in `[ClassInitialize]` only when it is expensive and read-only; expected exceptions with `Assert.ThrowsExactly<T>` or `Assert.Throws<T>` (MSTest 4 has no `ThrowsException`; do not use `[ExpectedException]`).
- Integration test database setup (real database in Docker via Testcontainers proposed): TBD (decided in architecture ADR).
- UI acceptance criteria (pages, user flows): end-to-end tests with Playwright for .NET (`Microsoft.Playwright.MSTest`, test classes derive from `PageTest`), run by `dotnet test`.
- Playwright: one user flow per test.
- App under test and base URL for e2e: TBD.
