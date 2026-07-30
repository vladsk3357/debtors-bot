# ADR 0018: Single DB for wizard state and Hangfire job storage

- Status: Accepted (updated by [0019](0019-sql-server-database.md))
- Date: 2026-07-30
- Supersedes: [0003](0003-redis-wizard-state-and-hangfire.md)

## Context

Compose and PaaS hosting are simpler with one database. Redis was only used for short-lived wizard FSM state and Hangfire storage; ledger data already lived in the app DB. ADR 0003 had already noted a single-DB path as viable.

## Decision

Use the application database (originally Postgres; now SQL Server per ADR 0019) for:

1. Conversation/wizard FSM state in table `conversation_states` (keyed by Telegram user id, `ExpiresAt` ~45 minutes, lazy expiry on read)
2. Hangfire storage on the same instance for the hourly reminder sweep (ADR 0014) — `Hangfire.SqlServer` after ADR 0019

Durable business data (debts, payments, reminder send log) stays in the same database. Reminder dedupe continues to use `reminder_logs`.

Redis is removed from the stack.

## Consequences

- Compose and health checks need only the application database.
- Ephemeral wizard/job metadata shares the ledger database.
- Losing the DB drops both ledger and in-progress wizards/Hangfire metadata.
- Wizard abandonment still self-cleans via `ExpiresAt` (checked on get).

## Alternatives considered

- **Keep Redis** — rejected to simplify hosting (one dependency).
- **In-memory wizard state** — rejected; breaks on restart and cannot span instances later.
