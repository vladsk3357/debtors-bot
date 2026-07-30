# ADR 0019: SQL Server as application database

- Status: Accepted
- Date: 2026-07-30
- Supersedes: [0002](0002-postgres-over-supabase-client.md)
- Updates: [0018](0018-postgres-wizard-state-and-hangfire.md)

## Context

Hosting prefers SQL Server in Docker Compose. Wizard FSM and Hangfire already share the application database (ADR 0018); only the engine changes.

## Decision

Use **SQL Server + EF Core + migrations** as the application database (`ConnectionStrings:SqlServer`).

1. Ledger tables, `conversation_states`, and Hangfire storage live on the same SQL Server instance.
2. Hangfire uses `Hangfire.SqlServer` (same connection string).
3. Compose runs `mcr.microsoft.com/mssql/server:2022-latest` with `MSSQL_SA_PASSWORD` from env.
4. One-shot tool `tools/DebtorsBot.MigrateToSqlServer` copies existing Postgres data into SQL Server when cutting over.

Identity remains Telegram user id.

## Consequences

- Local Compose and remote SQL Server differ only by connection string.
- Postgres packages and Testcontainers are removed from the main app.
- Losing SQL Server drops ledger, in-progress wizards, and Hangfire metadata.

## Alternatives considered

- **Keep Postgres** — rejected for this hosting preference.
- **SQLite** — rejected; weaker concurrent write story for Compose/multi-service.
