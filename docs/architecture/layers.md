# Layers

Status: not decided. Architecture style, layer split and dependency rules: TBD (decided in architecture ADR).
Area rules in `.claude/rules/` get their content and `paths:` once this is decided.

## Proposal under discussion (not a decision)
| Layer | Responsibility | May depend on |
|---|---|---|
| Domain | Entities, value objects, domain rules | nothing |
| Application | Use cases, validation, ports (interfaces) | Domain |
| Infrastructure | Persistence, implementations of ports | Application, Domain |
| Integrations | External services behind Application ports | Application, Domain |
| Web | UI and API host | Application (composition root wires Infrastructure) |
| ML (`ml/`) | Training; models consumed via an Application port | separate; contract = model file + schema |

## Why
TBD: reasons, alternatives considered (e.g. vertical slices, modular monolith), trade-offs. Record the decision as an ADR.
