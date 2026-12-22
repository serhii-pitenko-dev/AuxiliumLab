---
paths:
  - "src/AiSandBox.Statistics/**"
---
# Statistics context

- References only `AiSandBox.Simulation` `Contracts/` and `AiSandBox.SharedKernel`.
- Asks Simulation through its contract (`IGetSeriesResults`) at the moment of the query. Stores no results and no copy of them: a copy can differ from the results after a crash (ADR 0003).
- Simulation gives counts, sums, medians and extremes; their meaning (rates, averages, comparison, *same conditions*) belongs here, in the query (`Application/Queries/`).
- A figure without any episode to calculate it from is `null`, never 0. No rounding here; the UI rounds.
- Its own PostgreSQL schema is empty; it never reads the schema of Simulation.
