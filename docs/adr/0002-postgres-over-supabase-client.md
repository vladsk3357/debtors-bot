# ADR 0002: Postgres as source of truth; Supabase optional later

- Status: Superseded by [0019](0019-sql-server-database.md)
- Date: 2026-07-26

## Context

Debts, payments, and reminder dedupe are relational and durable. Supabase was considered for hosting convenience (Auth, Realtime, dashboard).

## Decision

Use **PostgreSQL + EF Core + migrations** as the application database.

Treat Supabase as an optional later option for **hosted Postgres only** (swap connection string). Do not integrate Supabase Auth, Realtime, or Storage clients.

Identity remains Telegram user id.

## Consequences

- Local Docker Postgres and VPS Postgres work the same way.
- Moving to Supabase later does not require rewriting bot logic.
- No free Supabase dashboard features unless/until the connection string points there.

## Alternatives considered

- **Supabase-first (Auth/Realtime/JS client)** — rejected; Telegram already owns identity, and the bot is a .NET process.
- **SQLite** — rejected; weaker concurrent write story and less natural for VPS/multi-service Compose.
