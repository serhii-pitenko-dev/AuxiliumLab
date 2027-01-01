# Test report 2

Commit `ec37e59` (fixes of TD-1 and TD-2). Changed since round 1: two UI components and one UI test class.

## Affected tests
`full-tests.ps1 affected 01b50982e48bbcdf68a9280d15ab5bf1ace1515c -Classes LiveRunTests`: exit code 0. UI.Web.UnitTests 1,221 passed, IntegrationTests (`LiveRunTests`) 11 passed, 0 failed, 0 skipped.

## OC-2 again (Architect, browser, 1700x950, Host of `ec37e59` from a scratch clone)
| Check | Observed | Result |
|---|---|---|
| TD-1: height | dropdown 53 px, journal 651 px with the settings open; it fills the column in a live run | pass |
| TD-2: emptying and Tab | calculated number back, focus in the field of stage 2, button gone; next Tab goes on to *Add below stage 2*, then no field looks focused | pass |
| TD-2: reset button by Enter | calculated number back, focus in the field of stage 2 | pass |
| New run on the same page | *Enemy 2* chosen, then *Run*: the new run begins with the hero (dropdown, ring, panel, journal) | pass |
| Dropdown by arrow keys | Enter, Down, Down, Enter chooses *Enemy 2* | pass |

AC-30 is complete with round 1. New defects: none.
