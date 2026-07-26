---
name: add-locale-string
description: >-
  Adds trilingual (English, Ukrainian, and Surzhyk) user-facing strings for
  Debtors Bot. Use when adding or changing bot messages, button labels,
  LocaleKeys, or i18n copy.
---

# Add locale string

## Steps

1. Add a constant to `LocaleKeys`.
2. Add the English template under `["en"]` in `JsonBotLocalizer`.
3. Add the Ukrainian template under `["uk"]` with the same `{0}` argument order.
4. Add the Surzhyk template under `["sur"]` with the same `{0}` argument order.
5. Reference the key via `IBotLocalizer.Get(...)` / `_localizer.Get(...)`.
6. Keep placeholders consistent across languages.

## Notes

- Language resolution: user override → Telegram `language_code` (`en*` → en, else uk). Surzhyk (`sur`) is chosen in Settings only.
- Prefer short Telegram-friendly wording.
