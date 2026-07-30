# Debtors Bot — Agent Guide

Telegram bot for tracking personal debts (who owes you, amounts, due dates, interest/fees, reminders).

## Stack

- .NET 10, ASP.NET Core Minimal API
- Telegram.Bot (long polling Dev / webhook Prod)
- SQL Server + EF Core, Hangfire
- Docker Compose

## Layout

```
src/DebtorsBot.Host           # HTTP, DI, health, webhook
src/DebtorsBot.Application    # UpdateRouter, wizards, abstractions
src/DebtorsBot.Domain         # Entities, balance rules
src/DebtorsBot.Infrastructure # EF, Telegram, Hangfire
tools/                        # One-shot utilities (e.g. Postgres→SQL Server migrate)
docs/adr/                     # Architecture decisions (binding)
.cursor/rules/                # Cursor-scoped conventions
.cursor/skills/               # Task playbooks
```

## Commands

```bash
dotnet build
dotnet test   # Infrastructure.Tests needs Docker (Testcontainers: SQL Server)
dotnet run --project src/DebtorsBot.Host
docker compose --env-file .env up --build
dotnet tool run dotnet-ef migrations add <Name> \
 --project src/DebtorsBot.Infrastructure \
 --startup-project src/DebtorsBot.Host \
 --output-dir Persistence/Migrations
```

Health: `GET http://localhost:8080/health`

## Config

- Copy `.env.example` → `.env` (never commit `.env`)
- Required: `TELEGRAM_BOT_TOKEN`, `MSSQL_SA_PASSWORD`, `ConnectionStrings__SqlServer`
- `Telegram__Mode`: `LongPolling` | `Webhook`
- Production `/hangfire`: set `HangfireDashboard__Username` and `HangfireDashboard__Password` (Basic Auth)

Verify token: `curl -4 "https://api.telegram.org/bot$TOKEN/getMe"` → `"ok":true`

## Product constraints (see ADRs)

- Multi-user isolation by Telegram user id
- Interest/fees: per debt + user defaults; applied once at creation; editable later on open debts
- No messaging debtors; no group chats
- i18n: Ukrainian + English + Surzhyk for every user-facing string
- Prefer extending the custom wizard FSM (`conversation_states`); do not add heavy bot frameworks

## Agent habits

- Read relevant ADR before changing architecture
- Keep Host thin; put logic in Application/Domain/Infrastructure
- Filter all debt queries by `OwnerTelegramUserId`
- After behavior changes: `dotnet build` and `dotnet test`
- Do not commit secrets or amend pushed history
