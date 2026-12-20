# Glossary

Living document. Use these terms in specs, plans, code and reviews. When a spec introduces a new term, the Architect adds it here in the same change.

| Term | Meaning | Not to be confused with |
|---|---|---|
| Actor | A body in the world (hero, enemy). Only executes actions; does not decide. | "Agent" is not used for in-world entities. |
| DecisionMaker ("brain") | Chooses the next action for an actor: Random, A*, Scripted, AI. | "Policy" is not used for this in .NET code. |
| Observation | What an actor sees at a step; input to a DecisionMaker. | |
| Action | What an actor does at a step; output of a DecisionMaker. | |
| Episode | One run of the world from start to an end condition. | |
| Series | N episodes run with the same setup, for statistics. Resumable after a restart: unfinished episodes are rerun. | Training run |
| Training run | A run that trains an ML model (a policy) through the background worker. Non-interruptible: `Running -> Completed \| Failed`; an interrupted run is marked `Failed` and never resumed. | Series |
| EpisodeSetup | Parameters of an episode, including which brain each actor uses and the seed. | |
| Seed | The value that initializes the episode RNG; with it an episode can be replayed. | |
| Step | One tick: observations -> decisions -> actions applied to the world. | |
| policy | A trained model used by the AI brain (training stack: TBD, see ADR 0003 "Still open"). Lowercase, ML side only. | DecisionMaker |
| Bounded context | A backend module with its own model and onion (Simulation, Decision, Statistics). | |
