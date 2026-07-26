# ADR 0012: Debtor lending trust advice

- Status: Accepted
- Date: 2026-07-26

## Context

When adding another debt for someone who already appears in the ledger, the lender wants a quick signal of whether past repayment behavior supports lending again. Portfolio **Health** (ADR 0011) only answers “is this open debt on schedule?” — not “is this person reliable?”

## Decision

Compute **lending trust** advice from that debtor’s history for the current owner (Telegram user id):

- Verdicts: `Unknown` (no history), `WorthIt`, `Caution`, `NotRecommended`
- Rule-based, explainable reasons (overdue open debts, late paid closures, open active book, on-time rate)
- Hard override: any overdue open debt with remaining balance → `NotRecommended`
- Advisory only: never blocks creating a debt
- Shown in Add Debt right after the debtor name is captured
- Computed on read; not stored

Trust is separate from schedule Health naming and UX.

## Consequences

- Lenders get context before entering amount/terms.
- Cold start is honest (`Unknown`) instead of false confidence.
- Cancelled debts are ignored for on-time stats in v1.
- No cross-currency exposure caps in v1.

## Alternatives considered

- **Reuse Health labels** — rejected; conflates schedule with creditworthiness.
- **Numeric 0–100 score in UI** — deferred; three buckets + reasons fit Telegram better.
- **Block Add Debt on NotRecommended** — rejected; personal lending is discretionary.
