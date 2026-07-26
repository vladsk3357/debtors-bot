# ADR 0013: Per-debtor history ledger (text)

- Status: Accepted
- Date: 2026-07-26

## Context

Open-debt list and detail show current balances and payment lines for active debts only. Users also need a readable past ledger for one person (paid and cancelled included) without leaving Telegram for charts or a global activity feed.

## Decision

Expose a **per-debtor text history** flow:

- Entry: main menu **History** and `/history`
- Debtor picker (owner-scoped), then a single message ledger of **all** debts for that debtor
- Newest debts first; nested payment lines; compact text progress for open/partial balances
- Deep link into existing debt detail (`debt:{id}`); Paid/Cancelled details are read-only (no pay/edit actions)
- Truncate older sections if over Telegram’s message length limit
- Text + keyboards only — no generated chart images

History stays owner-isolated via `OwnerTelegramUserId` on every query.

## Consequences

- Closed debts become browsable without a separate schema or audit event store.
- Long histories may truncate older debts in the ledger message.
- Not a chronological cross-debtor activity feed.

## Alternatives considered

- **Global activity timeline** — deferred; per-debtor is the higher-value lens for personal lending.
- **Chart / photo visualization** — rejected for v1; adds media deps and send APIs without enough UX gain in-chat.
