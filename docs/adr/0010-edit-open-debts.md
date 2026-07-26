# ADR 0010: Edit open debts field-by-field

- Status: Accepted
- Date: 2026-07-26
- Supersedes: ADR 0006 note that post-create editing was out of scope

## Context

Users need to correct amount, dates, currency, interest/fees, notes, or debtor identity after a debt is created.

## Decision

- Allow editing only for `Open` and `PartiallyPaid` debts.
- UX: debt details → **Edit** → choose one field → enter value → save and return to details actions.
- Persist via `IDebtService.UpdateDebtAsync` with a partial `DebtUpdate`; recalculate status from remaining balance after term changes.
- Implement the flow in `EditDebtWizard` (not inline in `UpdateRouter`) to keep the router smaller.

## Consequences

- Changing principal/interest can change remaining and even flip status to `Paid` if payments already cover the new total.
- Paid/cancelled debts stay immutable for **term** edits (principal, dates, interest, debtor, notes). Payment lines are corrected via ADR 0015 (edit/delete), not through this wizard.

## Alternatives considered

- **Full re-run of Add Debt wizard** — heavier UX for a single field change.
- **Inline edit of all fields in one form** — poor fit for Telegram message UX.
