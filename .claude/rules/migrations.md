---
paths:
  - "src/AiSandBox.Migrations/**"
---
# Migrations

- EF Core migrations of all contexts live here (`MigrationsAssembly`), one PostgreSQL schema per context. Mappings stay in each context's `Infrastructure/`. The contexts grant this project `InternalsVisibleTo` to reach their internal `DbContext`s.
- Also here: the console migration runner, SQL scripts, seeds and views. The runner gets the `DbContext`s through `Add<Context>`, the only place with the connection, migrations assembly and history table settings.
- Add a migration from the repository root (`dotnet tool restore` first; never the global `dotnet-ef`):
  `dotnet ef migrations add <Name> --project src/AiSandBox.Migrations --startup-project src/AiSandBox.Migrations --context <Context>DbContext --output-dir <Context>/Migrations`
- Apply: `dotnet run --project src/AiSandBox.Migrations`.
- No business logic in the database: no data-changing triggers or stored procedures. Views and materialized views for statistics are allowed; a context's views read only its own schema.
