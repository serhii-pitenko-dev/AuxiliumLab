---
paths:
---
# Test rules

Applies to: tests/** (glob TBD until solution project names are agreed).

- Test behavior, not implementation details; name tests after the behavior.
- Unit test projects are named `<Project>.UnitTests` (preflight runs them as the baseline); integration and Playwright tests live in other projects.
- Framework: TBD (xUnit proposed). Integration tests against real PostgreSQL in Docker (Testcontainers proposed).
- Deterministic: control time, randomness and network.
- UI acceptance criteria (Blazor pages, user flows): end-to-end tests with Playwright for .NET (`Microsoft.Playwright.Xunit` or the package matching the chosen framework), run by `dotnet test`.
- Playwright tests: locate by role, label or test id, not CSS structure; rely on auto-waiting, no fixed sleeps; one user flow per test.
- App under test and base URL for e2e: TBD.
- TBD
