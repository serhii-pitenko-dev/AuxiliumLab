---
paths:
---
# Test rules

Applies to: tests/** (glob TBD until solution project names are agreed).

- Test behavior, not implementation details; name tests after the behavior.
- Unit test projects are named `<Project>.UnitTests` (preflight runs them as the baseline); integration and Playwright tests live in other projects.
- Test framework (xUnit proposed): TBD (decided in architecture ADR).
- Integration test database setup (real database in Docker via Testcontainers proposed): TBD (decided in architecture ADR).
- Deterministic: control time, randomness and network.
- UI acceptance criteria (pages, user flows): end-to-end tests with Playwright for .NET (`Microsoft.Playwright.Xunit` or the package matching the chosen framework), run by `dotnet test`.
- Playwright tests: locate by role, label or test id, not CSS structure; rely on auto-waiting, no fixed sleeps; one user flow per test.
- App under test and base URL for e2e: TBD.
- TBD
