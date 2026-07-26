# ADR 0011: Portfolio track health (on track / at risk / off track)

- Status: Accepted
- Date: 2026-07-26

## Context

Users want a PM-style signal for whether debts are healthy vs needing attention, without opening each item.

## Decision

Derive schedule health from due date vs today for open debts with remaining balance:

- **Off track**: due date in the past
- **At risk**: due today through 3 days ahead (aligned with reminder window)
- **On track**: due later than 3 days

Expose:

- Main menu **Health** (`/health`, `/status`)
- Portfolio summary counts + overall worst status
- Lists of off-track and at-risk debts with deep links
- Health label on debt list/detail lines

Health is computed, not stored.

## Consequences

- Instant visibility of overdue and soon-due debts.
- Schedule date for health is `EffectiveDueOn` (promised date or next unpaid installment when present; otherwise `DueOn`) — see ADR 0017.
- “Today” is the owner’s local calendar day (see ADR 0014; previously UTC).

## Alternatives considered

- **Manual status field** — rejected for v1; schedule already implies health.
- **RAG / traffic-light on currency totals only** — less actionable than per-debt schedule health.
