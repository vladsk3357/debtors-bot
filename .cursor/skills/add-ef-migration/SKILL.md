---
name: add-ef-migration
description: >-
  Creates and applies EF Core SQL Server migrations for Debtors Bot.
  Use when changing entities, AppDbContext, schema, or when the user asks for a migration.
---

# Add EF migration

## Steps

1. Change entities / `AppDbContext` fluent config first.
2. Create migration:
   ```bash
   dotnet tool run dotnet-ef migrations add <Name> \
     --project src/DebtorsBot.Infrastructure \
     --startup-project src/DebtorsBot.Host \
     --output-dir Persistence/Migrations
   ```
3. Review the generated migration (no accidental drops).
4. Apply via app startup (`MigrateDatabaseAsync`) or:
   ```bash
   dotnet tool run dotnet-ef database update \
     --project src/DebtorsBot.Infrastructure \
     --startup-project src/DebtorsBot.Host
   ```
5. `dotnet build` after generating.

## Constraints

- Money decimals need precision.
- Preserve owner isolation columns and `reminder_logs` unique index semantics.
