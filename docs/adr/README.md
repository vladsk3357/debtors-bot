# Architecture Decision Records

This folder captures significant technical decisions for Debtors Bot.

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-single-process-layered-architecture.md) | Single-process layered ASP.NET Core architecture | Accepted |
| [0002](0002-postgres-over-supabase-client.md) | Postgres as source of truth; Supabase optional later | Superseded by 0019 |
| [0003](0003-redis-wizard-state-and-hangfire.md) | Redis for wizard state and Hangfire job storage | Superseded by 0018 |
| [0004](0004-custom-fsm-over-bot-frameworks.md) | Custom conversation FSM with Telegram.Bot | Accepted |
| [0005](0005-hybrid-telegram-ux.md) | Hybrid keyboards + multi-step wizards | Accepted |
| [0006](0006-interest-fees-per-debt.md) | Interest/fees per debt with user defaults | Accepted |
| [0007](0007-long-polling-dev-webhook-prod.md) | Long polling in Development, webhook in Production | Accepted |
| [0008](0008-telegram-identity-and-isolation.md) | Telegram user id isolation; no debtor messaging | Accepted |
| [0009](0009-i18n-uk-en.md) | Ukrainian, English, and Surzhyk localization | Accepted |
| [0010](0010-edit-open-debts.md) | Edit open debts field-by-field | Accepted |
| [0011](0011-portfolio-track-health.md) | Portfolio track health (on track / at risk / off track) | Accepted |
| [0012](0012-debtor-lending-trust.md) | Debtor lending trust advice | Accepted |
| [0013](0013-debtor-history-ledger.md) | Per-debtor history ledger (text) | Accepted |
| [0014](0014-user-timezone-reminder-prefs.md) | User timezone and reminder preferences | Accepted |
| [0015](0015-cancel-debt-and-payment-corrections.md) | Cancel debt and payment corrections | Accepted |
| [0016](0016-find-and-csv-export.md) | Find filters and CSV document export | Accepted |
| [0017](0017-installments-and-promised-dates.md) | Installment plans and promised dates | Accepted |
| [0018](0018-postgres-wizard-state-and-hangfire.md) | Single DB for wizard state and Hangfire job storage | Accepted (updated by 0019) |
| [0019](0019-sql-server-database.md) | SQL Server as application database | Accepted |
