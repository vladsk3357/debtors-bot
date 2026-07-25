---
name: smoke-docker-telegram
description: >-
  Smoke-checks Debtors Bot Docker Compose and Telegram connectivity.
  Use when /start fails, Compose misbehaves, health checks fail, or debugging bot token / polling issues.
---

# Smoke Docker + Telegram

## Steps

1. Confirm `.env` has `TELEGRAM_BOT_TOKEN` (never print the full token in chat logs if avoidable).
2. Verify token from host:
   ```bash
   curl -4 -sS "https://api.telegram.org/bot$TOKEN/getMe"
   ```
   Expect `"ok":true`. `502` usually means bad/revoked token; `401` means malformed token.
3. Start stack:
   ```bash
   docker compose --env-file .env up -d --build
   ```
4. Check:
   ```bash
   curl -s http://localhost:8080/health
   docker compose logs bot --tail 50
   ```
   Look for `Starting Telegram long polling` (Dev) without repeated 502 loops.
5. If polling hangs with IPv6 timeouts, keep using `TelegramBotClientFactory` (IPv4 connect callback).
6. After changing `.env`, force recreate:
   ```bash
   docker compose --env-file .env up -d --force-recreate bot
   ```

## Do not

- Commit `.env`
- Change host ports away from 5432/6379 unless asked
