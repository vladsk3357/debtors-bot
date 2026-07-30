# ADR 0003: Redis for wizard state and Hangfire job storage

- Status: Superseded by [0018](0018-postgres-wizard-state-and-hangfire.md)
- Date: 2026-07-26

## Context

Multi-step Telegram wizards need short-lived per-user state. Reminders need a job runner with retries. Redis was already desired in the stack.

## Decision

Use Redis for:

1. Conversation/wizard FSM state keyed by Telegram user id (TTL ~45 minutes)
2. Hangfire storage for the reminder sweep (hourly; see ADR 0014)

Durable business data (debts, payments, reminder send log) stays in Postgres. Reminder dedupe uses `reminder_logs` in Postgres so job retries do not double-send.

## Consequences

- Wizard abandonment cleans itself via TTL.
- Compose requires both Postgres and Redis.
- Losing Redis drops in-progress wizards and Hangfire metadata, not ledger data.

## Alternatives considered

- **Postgres-only for wizard state and jobs** — viable, but TTL conversation state and Hangfire-on-Redis matched preferences and kept ephemeral data out of the ledger DB. Chosen later in ADR 0018 for simpler hosting.
- **In-memory wizard state** — rejected; breaks on restart and cannot span instances later.
