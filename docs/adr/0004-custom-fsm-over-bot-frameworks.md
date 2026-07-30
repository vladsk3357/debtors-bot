# ADR 0004: Custom conversation FSM with Telegram.Bot

- Status: Accepted
- Date: 2026-07-26

## Context

The bot needs multi-step forms (add debt, record payment) and a stable Telegram client. Several .NET bot frameworks provide FSM helpers (TeleFlow, Tebot/Orleans, MinimalTelegramBot, controller wrappers).

## Decision

Use the official **`Telegram.Bot`** client plus a **small custom Postgres-backed wizard FSM** in application code (`UpdateRouter` + `ConversationState`; see ADR 0018).

Avoid heavy or early-stage bot frameworks for v1.

## Consequences

- Explicit, easy-to-debug step transitions.
- No framework lock-in or Orleans runtime cost.
- Wizard logic is hand-maintained as flows grow.

## Alternatives considered

- **Tebot / Orleans grains** — powerful isolation, too heavy for this app.
- **TeleFlow / MinimalTelegramBot alphas** — faster FSM demos, weaker long-term certainty.
- **Controller-attribute conversation libraries** — less control over FSM TTL and hybrid keyboards.
