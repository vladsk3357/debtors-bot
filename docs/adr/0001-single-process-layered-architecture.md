# ADR 0001: Single-process layered ASP.NET Core architecture

- Status: Accepted
- Date: 2026-07-26

## Context

Debtors Bot is a personal multi-user Telegram ledger. It needs HTTP endpoints (health, webhook), background polling, and reminder jobs. Scale is expected to stay small (one VPS / Docker Compose).

## Decision

Ship one ASP.NET Core Minimal API process with four projects:

- `DebtorsBot.Host` — composition root, HTTP, health
- `DebtorsBot.Application` — update routing, wizards, use-case orchestration
- `DebtorsBot.Domain` — entities and balance rules
- `DebtorsBot.Infrastructure` — EF Core (SQL Server), Telegram.Bot, Hangfire

Telegram transport (long polling vs webhook) is a config switch over the same handlers.

## Consequences

- Simple deploy: one container, one process.
- Clear boundaries without microservice ops cost.
- Reminder worker and bot share the same process; independent scale-out later requires extraction.

## Alternatives considered

- **Microservices (bot / API / worker)** — rejected as overkill for one bot and one database.
- **Azure Functions / serverless only** — awkward for long polling and sticky conversation state.
- **Single project with no layers** — faster initially, harder to keep Telegram UI and money rules separate.
