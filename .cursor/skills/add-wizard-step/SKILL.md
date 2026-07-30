---
name: add-wizard-step
description: >-
  Adds or changes a SQL Server–backed Telegram wizard step in Debtors Bot
  (UpdateRouter, ConversationState, CallbackData, LocaleKeys, en/uk strings).
  Use when adding bot dialog steps, wizard flows, inline callbacks, or /cancel behavior.
---

# Add wizard step

## Steps

1. Add any new callback constants to `CallbackData` / `WizardSteps` / `WizardNames` in Application.
2. Extend `ConversationState` data keys only if needed (string dictionary).
3. Handle the step in `UpdateRouter` (text and/or callback branches). Keep `/cancel` clearing state.
4. Add `LocaleKeys` entries and both `en` + `uk` strings in `JsonBotLocalizer`.
5. Prefer inline keyboards for finite choices; typed input for amounts/dates/free text.
6. Persist durable results through `IDebtService` / `IUserService` — not wizard state.
7. Run `dotnet build` (and tests if domain/balance touched).

## Do not

- Store long-lived ledger data in `conversation_states`
- Skip Ukrainian strings
- Bypass `OwnerTelegramUserId` checks
