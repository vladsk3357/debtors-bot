# ADR 0015: Cancel debt and payment corrections

- Status: Accepted
- Date: 2026-07-26

## Context

Users need to write off or forgive an open debt without deleting its payment ledger, and to fix mistaken payment amount/date/method/note (including undoing a wrong Mark paid). `DebtStatus.Cancelled` existed with no write path; payments were append-only.

## Decision

1. **Cancel debt:** allowed for `Open` / `PartiallyPaid` only. Set `Status = Cancelled`; keep all payments; remaining is forgiven. No un-cancel. Cancelled debts stay visible in per-debtor history (ADR 0013) and remain read-only for term edits and payments.
2. **Payment corrections:** edit amount/date/method/note and hard-delete (with confirm) for debts that are `Open`, `PartiallyPaid`, or `Paid`. Reject corrections on `Cancelled`. After mutate, recalculate status via `DebtBalanceCalculator.ResolveStatus` (may reopen `Paid` → `Open` / `PartiallyPaid`).
3. UX: debt details → Cancel (confirm Yes/No, no wizard state) or Fix payments → pick payment → field menu / delete confirm (`PaymentCorrectionWizard`).
4. Persist via `IDebtService.CancelDebtAsync` / `UpdatePaymentAsync` / `DeletePaymentAsync`; expose `PaymentLine.Id` for callbacks.

## Consequences

- Cancelled remains sticky in `ResolveStatus`; reminders and open lists already exclude cancelled.
- Paid debts can be reopened by deleting or reducing payments; term edits (ADR 0010) still only apply to Open/PartiallyPaid.
- Hard delete of payments is intentional for a personal ledger (no soft-delete audit table in v1).

## Alternatives considered

- **Block cancel when payments exist** — worse for write-offs after partial repayment.
- **Void payments on cancel** — loses ledger fidelity.
- **Delete-only corrections** — forces re-entry for small typos.
- **Allow payment edits on Cancelled** — conflicts with closed write-off semantics.
