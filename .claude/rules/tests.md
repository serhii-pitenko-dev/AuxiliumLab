---
paths:
---
# Test rules

Applies to: tests/** (glob TBD until solution project names are agreed).

- Test behavior, not implementation details; name tests after the behavior.
- Unit test projects are named `<Project>.UnitTests` (preflight runs them as the baseline); integration and Playwright tests live in other projects.
- Test framework: MSTest. `[TestClass]` / `[TestMethod]`; data-driven tests with `[DataRow]`; per-test setup in `[TestInitialize]`, shared setup in `[ClassInitialize]` only when it is expensive and read-only; assert with `Assert`/`CollectionAssert`, expected exceptions with `Assert.ThrowsExactly<T>` or `Assert.Throws<T>` (MSTest 4 has no `ThrowsException`; do not use `[ExpectedException]`).
- Integration test database setup (real database in Docker via Testcontainers proposed): TBD (decided in architecture ADR).
- Deterministic: control time, randomness and network.
- UI acceptance criteria (pages, user flows): end-to-end tests with Playwright for .NET (`Microsoft.Playwright.MSTest`, test classes derive from `PageTest`), run by `dotnet test`.
- Playwright tests: locate by role, label or test id, not CSS structure; rely on auto-waiting, no fixed sleeps; one user flow per test.
- App under test and base URL for e2e: TBD.
- TBD
