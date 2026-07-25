# ADR 0008: Telegram user id isolation; no debtor messaging

- Status: Accepted
- Date: 2026-07-26

## Context

The bot may be used by more than one person. Debtors may have Telegram usernames. Messaging debtors from the bot was considered for reminders/collection.

## Decision

- Treat each Telegram user as a tenant: every query filters by `OwnerTelegramUserId`.
- Identify debtors by free-text name and/or `@username` for the owner’s ledger only.
- v1 does **not** message debtors or operate in group chats.
- Reminders go only to the lending user.

## Consequences

- Private ledger semantics; lower spam/privacy risk.
- Username on a debtor is informational, not an invitation to DM them.
- Multi-user works with a single bot token.

## Alternatives considered

- **Message debtors from the bot** — deferred for privacy and abuse risk.
- **Shared household ledger** — out of scope; would need explicit sharing model.
