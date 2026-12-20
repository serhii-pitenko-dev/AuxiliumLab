# Layers

Status: draft. Project names TBD; area rules in `.claude/rules/` get their `paths:` once names are agreed.

| Layer | Responsibility | May depend on |
|---|---|---|
| Domain | Entities, value objects, domain rules | nothing |
| Application | Use cases, validation, ports (interfaces) | Domain |
| Infrastructure | Persistence (EF Core, PostgreSQL), implementations of ports | Application, Domain |
| Integrations | External services (gRPC, HTTP) behind Application ports | Application, Domain |
| Web | Blazor WASM UI and API host | Application (composition root wires Infrastructure) |
| ML (`ml/`) | Training in Python; ONNX models consumed via an Application port | separate; contract = model file + schema |

## Why
TBD: reasons for this split, alternatives considered, trade-offs. Record significant decisions as ADRs.
