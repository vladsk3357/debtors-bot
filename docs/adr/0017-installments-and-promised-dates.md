# ADR 0017: Installment plans and promised dates

- Status: Accepted
- Date: 2026-07-26

## Context

A single contractual `DueOn` forced users to overwrite the due date when renegotiating or splitting repayment. ADR 0011 deferred custom promised dates; health and reminders keyed only off `DueOn`.

## Decision

1. **`PromisedOn`** (optional `DateOnly` on `Debt`): renegotiated pay-by date when there is **no** installment plan. Setting is offered only without installments.
2. **`DebtInstallment`** child rows (`Sequence`, `Amount`, `DueOn`): multi-payment plan on one debt. Created/replaced from debt detail only (not Add Debt). Creating/replacing a plan **clears `PromisedOn`**. At least two installments; sum of amounts must equal current remaining (0.01 tolerance).
3. **`EffectiveDueOn`** drives health, reminders, find due filters, and CSV schedule columns:
   - Plan present → next unpaid installment due (FIFO by sequence from total paid)
   - Else → `PromisedOn ?? DueOn`
4. Payments remain actuals; installment covered/partial/unpaid is **derived**, not stored. No payment↔installment link table.
5. Contractual `DueOn` stays required and editable. Lending trust lateness continues to use `DueOn` only.

## Consequences

- Health and reminders follow the active schedule without losing the original contractual due.
- Payment corrections (ADR 0015) automatically reshape installment progress via FIFO.
- Reminder dedupe stays one signal per debt per day (`DebtId`, `Kind`, `ReminderDate`).

## Alternatives considered

- **Link each payment to an installment id** — brittle with corrections; rejected.
- **Store installment paid status** — drifts from payment ledger; rejected.
- **N child debts per installment** — fragments history and trust; rejected.
- **Messaging debtors about installments** — out of scope (ADR 0008).
