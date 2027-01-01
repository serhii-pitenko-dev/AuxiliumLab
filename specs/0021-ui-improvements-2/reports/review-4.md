# Review 4: the fix of RV-4

**Verdict: approve.** RV-4 is fixed, nothing new found. Reviewed commit `452ba12c2f12507f5d81badeb8eac052565b89b0`, compared with `d14bc42d8db19b44c85dee735a527c8ad71be017`. Shortened by the Architect.

- Only `tests/Shared/Integration/PostgresServer.cs` changed, besides documents. The mechanical checks of round 3 still count, `src` is unchanged.
- `TcpListener.Create(port)` with `ExclusiveAddressUse = true` before `Start()` is the variant that saw all four cases in round 3. Errors, range and number of attempts are as before. Requirement 38 is kept.
- Limit: another program can still take the port between the check and the start of the container.
- The affected tests on this commit passed after the review (Architect, exit code 0).
