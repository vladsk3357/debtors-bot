# ADR 0007: Long polling in Development, webhook in Production

- Status: Accepted
- Date: 2026-07-26

## Context

Telegram bots can receive updates via long polling or webhooks. Local Docker often lacks a public HTTPS URL; a VPS deploy can expose one.

## Decision

Control transport with `Telegram__Mode`:

- **`LongPolling`** (default in Development): hosted service polls Telegram.
- **`Webhook`** (Production): Minimal API `POST /telegram/webhook` with `X-Telegram-Bot-Api-Secret-Token`; startup calls `setWebhook`.

Both modes share `TelegramUpdateProcessor` / `UpdateRouter`.

## Consequences

- Local setup needs only a bot token.
- Production needs HTTPS base URL + webhook secret.
- Only one mode should be active per environment to avoid competing consumers.

## Alternatives considered

- **Webhook everywhere** — rejected for local friction (tunneling).
- **Long polling in production** — acceptable for a single instance, but webhook is preferred once publicly hosted.
