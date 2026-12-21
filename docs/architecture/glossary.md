# Glossary

Living document. Use these terms in specs, plans, code and reviews. When a spec introduces a new term, the Architect adds it here in the same change.

| Term | Meaning | Not to be confused with |
|---|---|---|
| Grid object | Anything placed on the grid: block, exit, actor. Has an id, a position and the characteristics of its kind. | |
| Block | A grid object that is neither transparent nor passable. | |
| Exit | The grid object that the actor has to reach; entering its cell ends the episode with success. | |
| Transparent | Characteristic of a grid object: it can be seen through. | Passable |
| Passable | Characteristic of a grid object: another object can enter its cell. | Transparent |
| Coordinates | Zero-based cell position. X grows from left to right, Y from bottom to top; (0, 0) is the bottom left cell. The same everywhere; only the code that draws the grid flips Y. | Screen coordinates (Y grows down) |
| State | The grid size and all grid objects at one moment. No counters, seed, speed or brain. | The state of a series |
| Actor | A body in the world (hero, enemy). Only executes actions; does not decide. | "Agent" is not used for in-world entities. |
| DecisionMaker ("brain") | Chooses the next action for an actor: Random, A*, Scripted, AI. | "Policy" is not used for this in .NET code. |
| Observation | What an actor sees at a step; input to a DecisionMaker. | |
| Action | What an actor does at a step; output of a DecisionMaker. | |
| Episode | One run of the world from start to an end condition. | |
| Series | N episodes run with the same setup, for statistics. Resumable after a restart: unfinished episodes are rerun. | Training run |
| Training run | A run that trains an ML model through the background worker. Non-resumable: `Running -> Completed \| Failed`; an interrupted run is marked `Failed` and never resumed. | Series |
| EpisodeSetup | Parameters of an episode, including which brain each actor uses and the seed. Decision gets only the actor ids, the brains and the seed, never the map. | |
| Seed | The value that initializes the episode RNG; with it an episode can be replayed. | |
| Step | One tick: observations -> decisions -> actions applied to the world. An actor moves at most one cell in a step. | Turn |
| Turn | Up to *speed* steps of an actor; *stay* ends it early. The length of an episode is limited in turns. | Step |
| Command | An application use case that changes state: handler -> aggregate -> save. Returns nothing or the id it created (ADR 0004). | An actor's Action; an event |
| Query | An application use case that only reads: handler -> read port -> DTO, never through the domain (ADR 0004). | |
| Read port | The interface a query reads through; declared in the query's folder in `Application/`, implemented in `Infrastructure/` with `AsNoTracking` projections or views. | Aggregate repository |
| Bounded context | A backend module with its own model and onion (Simulation, Decision, Statistics). | |
