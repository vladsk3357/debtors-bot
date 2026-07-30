# Debtors Bot

ASP.NET Core Minimal API Telegram bot for tracking personal debts: who owes you, how much, when they borrowed, when it is due, interest/fees, and payment reminders.

## Stack

- .NET 10 / ASP.NET Core Minimal API
- Telegram.Bot (long polling in Development, webhook in Production)
- SQL Server + EF Core (ledger, wizard FSM, Hangfire storage)
- Hangfire (hourly reminder sweep)
- Ukrainian + English + Surzhyk UI

## Features

- Multi-user isolation by Telegram user id
- Multi-currency: UAH, EUR, USD
- Configurable interest/fees: none, fixed fee, percent of principal (applied once at debt creation)
- Add debt wizard, list open debts, **edit open debts**, record partial payments, mark paid
- **Find**: filter by status, currency, schedule health, debtor, due-date range; **export CSV** as a Telegram document
- Portfolio **Health**: on track / at risk / off track by due date (owner local calendar)
- Reminders: 3 days before due, on due day, daily while overdue — at preferred local hour; mute + timezone in Settings
- `/cancel` exits any wizard

## Quick start (Docker)

1. Create a bot with [@BotFather](https://t.me/BotFather) and copy the token.
2. Copy env file and set the token and a strong SQL Server SA password:

```bash
cp .env.example .env
# edit TELEGRAM_BOT_TOKEN=...
# edit MSSQL_SA_PASSWORD=... (must meet SQL Server complexity rules)
```

3. Start everything:

```bash
docker compose --env-file .env up --build
```

4. Open Telegram, start a chat with your bot, send `/start`.

Health check: `http://localhost:8080/health`  
Hangfire dashboard: `http://localhost:8080/hangfire` (open in Development; Basic Auth in Production)

## Local run (without Docker for the app)

Start SQL Server:

```bash
docker compose --env-file .env up -d sqlserver
```

Configure `src/DebtorsBot.Host/appsettings.Development.json` or environment variables, then:

```bash
export Telegram__BotToken=123456:ABC...
export ConnectionStrings__SqlServer='Server=localhost,1433;Database=debtorsbot;User Id=sa;Password=YOUR_SA_PASSWORD;TrustServerCertificate=True'
dotnet run --project src/DebtorsBot.Host
```

EF migrations apply automatically on startup.

### Migrating data from Postgres

If you still have a Postgres volume with ledger data:

```bash
docker compose --env-file .env up -d sqlserver
# start old Postgres once if the volume still exists (image postgres:16-alpine, port 5432)
dotnet run --project tools/DebtorsBot.MigrateToSqlServer -- \
  --postgres "Host=localhost;Port=5432;Database=debtorsbot;Username=debtors;Password=debtors" \
  --sqlserver "Server=localhost,1433;Database=debtorsbot;User Id=sa;Password=YOUR_SA_PASSWORD;TrustServerCertificate=True"
```

Hangfire tables are not copied; the bot re-registers the hourly reminder job on startup.

## Configuration

| Setting | Description |
| --- | --- |
| `ConnectionStrings__SqlServer` | SQL Server connection string |
| `MSSQL_SA_PASSWORD` | SA password for Compose SQL Server (strong password required) |
| `Telegram__BotToken` | BotFather token |
| `Telegram__Mode` | `LongPolling` or `Webhook` |
| `Telegram__WebhookUrl` | Public HTTPS base URL (no path), e.g. `https://bot.example.com` |
| `Telegram__WebhookSecret` | Random secret sent as `X-Telegram-Bot-Api-Secret-Token` |
| `HangfireDashboard__Username` | Basic Auth username for `/hangfire` in Production |
| `HangfireDashboard__Password` | Basic Auth password for `/hangfire` in Production |

### Production webhook (VPS)

1. Put the app behind HTTPS (Caddy/Nginx/Traefik).
2. Set:

```bash
ASPNETCORE_ENVIRONMENT=Production
Telegram__Mode=Webhook
Telegram__WebhookUrl=https://your-domain.example
Telegram__WebhookSecret=long-random-string
Telegram__BotToken=...
ConnectionStrings__SqlServer=...
HangfireDashboard__Username=admin
HangfireDashboard__Password=long-random-string
```

3. On startup the app calls `setWebhook` to `{WebhookUrl}/telegram/webhook`.

Local development should keep `Telegram__Mode=LongPolling` (default in Development).

## Solution layout

```
src/
  DebtorsBot.Host/           Minimal API host, health, webhook endpoint
  DebtorsBot.Application/    Update router, wizards, abstractions
  DebtorsBot.Domain/         Entities and balance rules
  DebtorsBot.Infrastructure/ EF Core, Telegram, Hangfire
tools/
  DebtorsBot.MigrateToSqlServer/  One-shot Postgres → SQL Server copy
docs/adr/                    Architecture Decision Records
```

Architecture decisions are documented in [docs/adr/](docs/adr/README.md).

Agent guidance: [AGENTS.md](AGENTS.md), Cursor rules in `.cursor/rules/`, skills in `.cursor/skills/`.

## Bot commands / menu

- `/start` — main menu
- `/add` — add debt
- `/debts` — list open debts
- `/pay` — record payment
- `/history` — per-debtor history ledger (open + closed debts)
- `/find` — filter debts and export CSV
- `/health` or `/status` — portfolio on track / at risk / off track
- `/settings` — language, default currency, default interest
- `/cancel` — abort current wizard

Reply keyboard mirrors the main actions.

## Interest / balance

```
totalOwed = principal + interestOrFee
remaining = totalOwed - sum(payments)
```

- `None` → fee 0
- `FixedFee` → add `FeeAmount` once at creation
- `PercentOfPrincipal` → add `principal * rate / 100` once at creation

## License

Private / personal use unless you add a license.
