# ADR 0005: Hybrid keyboards + multi-step wizards

- Status: Accepted
- Date: 2026-07-26

## Context

Users need both quick navigation and free-form input (amounts, dates, names). Pure slash-command parsing is fast for power users but poor for i18n and validation. Button-only flows struggle with arbitrary amounts.

## Decision

Use a **hybrid UX**:

- Reply keyboard for main actions (add / list / pay / settings)
- Inline buttons for currencies, interest modes, debt picks, confirm/skip
- Multi-step text wizards for amounts, dates, debtor identity
- `/cancel` aborts any wizard

## Consequences

- Lower typing for IDs and enums.
- Wizard state must be tracked (see ADR 0003 / 0004).
- Some flows take multiple messages by design.

## Alternatives considered

- **Pure command text** (`/add 100 UAH @user …`) — rejected as primary UX.
- **Buttons only** — rejected; amounts and notes need typed input.
