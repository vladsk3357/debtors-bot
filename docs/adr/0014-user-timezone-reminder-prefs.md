# ADR 0014: User timezone and reminder preferences

- Status: Accepted
- Date: 2026-07-26

## Context

Due dates, portfolio health, and wizard “Today” defaults used UTC calendar days. Reminders ran once daily at 09:00 UTC. Users in non-UTC zones saw “due today” and received reminders on the wrong local day/hour. `User.TimeZone` existed but was unused.

## Decision

1. Store an IANA timezone id on `User.TimeZone` (default `UTC`). Settings exposes a curated city/zone list — no free-typed ids.
2. Evaluate due/health and wizard `date:today` / date defaults against the owner’s **local** calendar day.
3. Reminder preferences on `User`:
   - `ReminderHourLocal` (0–23, default `9`)
   - `RemindersMuted` (default `false`)
4. Hangfire runs an **hourly** sweep. For each open debt, send only when reminders are not muted and the owner’s local hour equals `ReminderHourLocal`. Classify kind (due in 3 days / due today / overdue) against local today. Dedupe still uses `(DebtId, Kind, ReminderDate)` with `ReminderDate` = owner local day.
5. Keep the fixed 3-day due-soon window (no per-user days-before).

Defaults preserve prior behavior for users who never open Settings (`UTC` + hour `9` + not muted ≈ former 09:00 UTC daily job).

## Consequences

- Health and reminders align with the user’s local midnight and preferred hour.
- Hourly jobs are slightly more load than one daily job; fine at personal-bot scale.
- Invalid/unknown timezone ids fall back to UTC.
- ADR 0011 health rules are unchanged; only the “today” basis moves from UTC to the owner timezone (see ADR 0011).

## Alternatives considered

- **Keep daily 09:00 UTC, local “today” only** — still wakes users at the wrong local time.
- **Per-user Hangfire schedules** — heavier to manage than a shared hourly filter.
- **Free-text IANA timezone** — error-prone in Telegram; curated list is enough for v1.
- **Custom days-before / quiet hours** — deferred.
