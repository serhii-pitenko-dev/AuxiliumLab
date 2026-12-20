---
paths:
  - "src/AiSandBox.Migrations/**"
---
# Migrations

- EF Core migrations of all contexts live here (`MigrationsAssembly`), one PostgreSQL schema per context. Mappings stay in each context's `Infrastructure/`. The contexts grant this project `InternalsVisibleTo` to reach their internal `DbContext`s.
- Also here: the console migration runner, SQL scripts, seeds and views.
- No business logic in the database: no data-changing triggers or stored procedures. Views and materialized views for statistics are allowed; a context's views read only its own schema.
