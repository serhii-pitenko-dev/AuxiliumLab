---
id: 0016-ready-map-ui  # <feature>: folder name; dependencies live only in specs/queue.md
status: draft          # draft | approved
approved:              # date, set by the architect only after the user's explicit approval
---
# Ready map in the UI

First notes, not discussed with the user yet. The user asked for this spec on 2026-12-25.

## Problem
A series can be started on one given map, from a step of a recording or from JSON, but only through the API (spec 0008, requirement 7); spec 0005 left it out of the UI. The user finds it interesting and wants it in the UI. With it one position can be played many times, for example to compare how the brains solve it.

## Scope
- In scope:
  - Start a series on a ready map from the UI.
- Out of scope:
  - Open, see Open questions.

## Requirements
Not written yet. From spec 0014, where it was taken out because the forms had no such choice: with a ready map the number of enemies is shown but cannot be changed, the distance is not there, and a change back to a generated map brings the fields back.

## Acceptance criteria
Not written yet.

## Constraints and assumptions
- The API exists: `startFrom` (series, episode, step) or `map` (JSON) in the start of a series, without width, height and share of blocks, and with enemies without their number and distance (spec 0014).
- A step after which the episode is won, or the hero is caught, cannot be a start.

## Open questions
- Where the user starts it: a button in the player of a recording ("start a series from this step"), a choice in Start series, or both?
- Is a map as JSON needed in the UI, or is a step of a recording enough?
- Also for a single run (live run)? The API has it only for series.
- Is a preview of the map shown in the form?
- Save maps under a name, or draw them by hand? Probably features of their own.
