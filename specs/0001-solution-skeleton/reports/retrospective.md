# Workflow pilot: retrospective of 0001

2026-12-21. The Architect's assessment, discussed with the user. The user is satisfied with the process; long spec discussions are intended, because later several approved specs are to be implemented unattended.

## Worked
- Feasibility checks before the code found a routing conflict and an unstable telemetry test design.
- Implementer, tester and reviewer succeeded in the first round; review left four minor findings, fixed the same day.
- Nobody bent the spec to the code: the implementer stopped at a requirement that could not be built, and the user decided.

## Did not work
| Problem | Change |
|---|---|
| Two packages required by the spec do not build on .NET 11; two external review rounds and the Architect missed it | trial build before approval, only for architecture changes (`stages/spec.md`) |
| Pass/fail UI checks went to the user | the Architect runs them in a browser (`stages/test.md`) |
| One session carried the spec and the implementation and reread its whole history at every step | one session per feature (`SKILL.md`) |
| Tester and reviewer tried to read the long spec review report | agents do not open it (`.claude/agents/`) |
| No procedure for changing an approved spec; done three times ad hoc, each time on the user's word | open |

## Token usage (from the session logs, thousands)
| Who | New input | Reread from cache | Output |
|---|---|---|---|
| Implementer | 97 | 737 | 29 |
| Tester | 100 | 968 | 32 |
| Reviewer, 2 rounds | 165 | 290 | 19 |
| Architect, 2026-12-21 | 641 | 20,234 | 83 |
| Architect, 2026-12-20 (spec) | 637 | 54,217 | 249 |

Spec and plan together are about 8 thousand tokens per agent (estimate), less than 10% of what it reads: worth reading in full.

## Not shown by the pilot
Real domain logic, serious defects with several rounds, batch mode. The code was too simple.
