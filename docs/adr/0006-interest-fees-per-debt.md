# ADR 0006: Interest and fees per debt with user defaults

- Status: Accepted
- Date: 2026-07-26

## Context

Interest and fees must be configurable. Options were: per user only, per debtor, or per debt. Accrual could be time-based/compound or simple.

## Decision

- Store **defaults on the user** (currency, interest type, rate, fee).
- Store **effective terms on each debt** (overridable at creation).
- Do **not** store interest config on the debtor entity.
- v1 modes: `None`, `FixedFee`, `PercentOfPrincipal`.
- Apply interest/fee **once at debt creation** for predictability.
- Balance: `remaining = principal + interestOrFee - sum(payments)`.

Editing terms after creation is supported for open / partially paid debts via the Edit flow (field-by-field). Paid and cancelled debts cannot be edited.

## Consequences

- Two loans to the same person can differ.
- Changing Settings affects only future debts.
- No compound or daily accrual complexity in v1.

## Alternatives considered

- **Per-debtor terms only** — rejected; too coarse when loan conditions differ.
- **User defaults only (no per-debt override)** — rejected; not flexible enough.
- **Time-based compound interest** — deferred; easy to get wrong for a personal ledger.
