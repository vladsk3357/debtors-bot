# ADR 0016: Find filters and CSV document export

- Status: Accepted
- Date: 2026-07-26

## Context

Open-debt list, per-debtor history, and portfolio health each answer a narrow question. Users also need to browse debts with combined filters (status, currency, schedule health, debtor, due-date range) and take a portable snapshot out of Telegram without charts or a global activity feed.

## Decision

1. **Find flow:** top-level **Find** menu and `/find`. Redis wizard `FindDebts` holds ephemeral filter chips (not persisted on `User`). Default status scope is open/partial; users can widen to all / paid / cancelled.
2. **Results:** owner-scoped filtered list (cap ~20 inline rows) with deep links into existing debt detail (`debt:{id}`). Empty filters stay on the hub with a localized empty message.
3. **CSV export:** build UTF-8 BOM CSV from the same filter criteria and send via Telegram **document** (`SendDocument`). Not a text dump; not chart/photo visualization (ADR 0013 unchanged).
4. **Isolation:** every query filters by `OwnerTelegramUserId`. Schedule health uses the owner’s local calendar day (ADR 0014).

## Consequences

- Requires extending `BotReply` with an optional document payload and `SendDocument` in the Telegram processor.
- Find coexists with My debts (fast open-only list) and History (per-debtor ledger).
- Large portfolios may need pagination later; v1 caps the inline result keyboard.

## Alternatives considered

- **Filters only inside My debts** — rejected; keeps the open list simple.
- **Text-only export** — rejected; hits Telegram message limits and is awkward for spreadsheets.
- **Global activity timeline** — still deferred (ADR 0013).
- **Persisted filter presets on User** — deferred; Redis wizard TTL is enough for a session.
