---
name: add-locale-string
description: >-
  Adds bilingual (English and Ukrainian) user-facing strings for Debtors Bot.
  Use when adding or changing bot messages, button labels, LocaleKeys, or i18n copy.
---

# Add locale string

## Steps

1. Add a constant to `LocaleKeys`.
2. Add the English template under `["en"]` in `JsonBotLocalizer`.
3. Add the Ukrainian template under `["uk"]` with the same `{0}` argument order.
4. Reference the key via `IBotLocalizer.Get(...)` / `_localizer.Get(...)`.
5. Keep placeholders consistent across languages.

## Notes

- Language resolution: user override → Telegram `language_code` (`en*` → en, else uk).
- Prefer short Telegram-friendly wording.
