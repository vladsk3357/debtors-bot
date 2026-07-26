using System.Globalization;
using System.Text;
using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Bot;

public sealed class InstallmentPlanWizard
{
    private readonly IDebtService _debts;
    private readonly IConversationStateStore _state;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;

    public InstallmentPlanWizard(
        IDebtService debts,
        IConversationStateStore state,
        IBotLocalizer localizer,
        BotUi ui)
    {
        _debts = debts;
        _state = state;
        _localizer = localizer;
        _ui = ui;
    }

    public async Task<BotReply?> TryStartFromCallbackAsync(
        Domain.Entities.User user,
        string lang,
        string callbackData,
        CancellationToken ct)
    {
        if (!callbackData.StartsWith(CallbackData.PlanPrefix, StringComparison.Ordinal)
            || callbackData == CallbackData.PlanClear
            || callbackData.StartsWith(CallbackData.PlanCountPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        if (!Guid.TryParse(callbackData[CallbackData.PlanPrefix.Length..], out var debtId))
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (summary is null || summary.Status is DebtStatus.Paid or DebtStatus.Cancelled)
        {
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
        }

        await _state.SetAsync(user.TelegramUserId, new ConversationState
        {
            Wizard = WizardNames.InstallmentPlan,
            Step = WizardSteps.PlanCount,
            Data =
            {
                ["DebtId"] = debtId.ToString(),
                ["Remaining"] = summary.Remaining.ToString(CultureInfo.InvariantCulture),
                ["Currency"] = summary.Currency.ToString(),
                ["BorrowedOn"] = summary.BorrowedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            }
        }, ct: ct);

        return CountPrompt(summary, lang);
    }

    public async Task<BotReply> ContinueAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("DebtId"), out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        return state.Step switch
        {
            WizardSteps.PlanCount => await HandleCountAsync(user, lang, state, debtId, update, ct),
            WizardSteps.PlanAmount => await HandleAmountAsync(user, lang, state, debtId, update, ct),
            WizardSteps.PlanDueOn => await HandleDueOnAsync(user, lang, state, debtId, update, ct),
            WizardSteps.Confirm => await HandleConfirmAsync(user, lang, state, debtId, update, ct),
            _ => await RestartCountAsync(user, lang, debtId, ct)
        };
    }

    public async Task<BotReply> StepBackAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        CancellationToken ct)
    {
        if (!Guid.TryParse(state.Data.GetValueOrDefault("DebtId"), out var debtId))
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        if (state.Step is WizardSteps.PlanCount)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            return summary is null
                ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                : new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.SteppedBack, lang),
                    ReplyKeyboard = _ui.MainReplyKeyboard(lang)
                };
        }

        if (state.Step is WizardSteps.Confirm)
        {
            var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
            state.Step = WizardSteps.PlanDueOn;
            state.Data["Index"] = (count - 1).ToString(CultureInfo.InvariantCulture);
            state.Data.Remove($"Due_{count}");
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return DuePrompt(lang, count, count);
        }

        if (state.Step is WizardSteps.PlanDueOn)
        {
            var index = int.Parse(state.Data.GetValueOrDefault("Index") ?? "0", CultureInfo.InvariantCulture);
            state.Data.Remove($"Due_{index + 1}");
            state.Step = WizardSteps.PlanAmount;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return AmountPrompt(state, lang, index + 1);
        }

        if (state.Step is WizardSteps.PlanAmount)
        {
            var index = int.Parse(state.Data.GetValueOrDefault("Index") ?? "0", CultureInfo.InvariantCulture);
            if (index == 0)
            {
                state.Step = WizardSteps.PlanCount;
                ClearPlanDraft(state);
                await _state.SetAsync(user.TelegramUserId, state, ct: ct);
                return await RestartCountAsync(user, lang, debtId, ct, prependSteppedBack: true);
            }

            state.Data.Remove($"Amount_{index + 1}");
            state.Data["Index"] = (index - 1).ToString(CultureInfo.InvariantCulture);
            state.Step = WizardSteps.PlanDueOn;
            state.Data.Remove($"Due_{index}");
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
            return DuePrompt(lang, index, count);
        }

        return await RestartCountAsync(user, lang, debtId, ct);
    }

    private async Task<BotReply> HandleCountAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        if (update.CallbackData == CallbackData.PlanClear)
        {
            var cleared = await _debts.ClearInstallmentPlanAsync(user.TelegramUserId, debtId, ct);
            await _state.ClearAsync(user.TelegramUserId, ct);
            if (cleared is null)
            {
                return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotEditable, lang) };
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.PlanCleared, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        var count = 0;
        if (update.CallbackData?.StartsWith(CallbackData.PlanCountPrefix, StringComparison.Ordinal) == true)
        {
            _ = int.TryParse(update.CallbackData[CallbackData.PlanCountPrefix.Length..], out count);
        }
        else if (!int.TryParse(update.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
        {
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            return summary is null
                ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                : CountPrompt(summary, lang);
        }

        if (count is < DebtSchedule.MinInstallments or > DebtSchedule.MaxInstallments)
        {
            var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
            return summary is null
                ? new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) }
                : CountPrompt(summary, lang);
        }

        var remaining = decimal.Parse(state.Data["Remaining"], CultureInfo.InvariantCulture);
        var amounts = DebtSchedule.SplitEqualAmounts(remaining, count);
        ClearPlanDraft(state);
        state.Data["Count"] = count.ToString(CultureInfo.InvariantCulture);
        for (var i = 0; i < amounts.Count; i++)
        {
            state.Data[$"Prefill_{i + 1}"] = amounts[i].ToString(CultureInfo.InvariantCulture);
        }

        state.Data["Index"] = "0";
        state.Step = WizardSteps.PlanAmount;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return AmountPrompt(state, lang, 1);
    }

    private async Task<BotReply> HandleAmountAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        var index = int.Parse(state.Data["Index"], CultureInfo.InvariantCulture);
        var seq = index + 1;
        var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);

        if (!BotInput.TryParseAmount(update.Text, out var amount) || amount <= 0)
        {
            return AmountPrompt(state, lang, seq);
        }

        state.Data[$"Amount_{seq}"] = amount.ToString(CultureInfo.InvariantCulture);
        state.Step = WizardSteps.PlanDueOn;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return DuePrompt(lang, seq, count);
    }

    private async Task<BotReply> HandleDueOnAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        var index = int.Parse(state.Data["Index"], CultureInfo.InvariantCulture);
        var seq = index + 1;
        var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
        var borrowedOn = DateOnly.Parse(state.Data["BorrowedOn"], CultureInfo.InvariantCulture);

        if (!BotInput.TryParseDate(update, UserDate.Today(user), out var date))
        {
            return DuePrompt(lang, seq, count);
        }

        if (date < borrowedOn)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.InvalidDate, lang) + "\n\n" +
                       _localizer.Get(LocaleKeys.PlanAskDueOn, lang, seq, count),
                InlineKeyboard = _ui.DateInline(lang)
            };
        }

        if (seq > 1)
        {
            var prevDue = DateOnly.Parse(state.Data[$"Due_{seq - 1}"], CultureInfo.InvariantCulture);
            if (date < prevDue)
            {
                return new BotReply
                {
                    Text = _localizer.Get(LocaleKeys.InvalidDate, lang) + "\n\n" +
                           _localizer.Get(LocaleKeys.PlanAskDueOn, lang, seq, count),
                    InlineKeyboard = _ui.DateInline(lang)
                };
            }
        }

        state.Data[$"Due_{seq}"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (seq < count)
        {
            state.Data["Index"] = seq.ToString(CultureInfo.InvariantCulture);
            state.Step = WizardSteps.PlanAmount;
            await _state.SetAsync(user.TelegramUserId, state, ct: ct);
            return AmountPrompt(state, lang, seq + 1);
        }

        state.Step = WizardSteps.Confirm;
        await _state.SetAsync(user.TelegramUserId, state, ct: ct);
        return ConfirmPrompt(state, lang);
    }

    private async Task<BotReply> HandleConfirmAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        Guid debtId,
        BotUpdate update,
        CancellationToken ct)
    {
        if (update.CallbackData != CallbackData.ConfirmAdd)
        {
            return ConfirmPrompt(state, lang);
        }

        var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
        var items = new List<InstallmentPlanItem>(count);
        for (var i = 1; i <= count; i++)
        {
            items.Add(new InstallmentPlanItem(
                decimal.Parse(state.Data[$"Amount_{i}"], CultureInfo.InvariantCulture),
                DateOnly.Parse(state.Data[$"Due_{i}"], CultureInfo.InvariantCulture)));
        }

        var saved = await _debts.ReplaceInstallmentPlanAsync(user.TelegramUserId, debtId, items, ct);
        await _state.ClearAsync(user.TelegramUserId, ct);
        if (saved is null)
        {
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.PlanInvalid, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.PlanSaved, lang, count),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private async Task<BotReply> RestartCountAsync(
        Domain.Entities.User user,
        string lang,
        Guid debtId,
        CancellationToken ct,
        bool prependSteppedBack = false)
    {
        var summary = await _debts.GetDebtAsync(user.TelegramUserId, debtId, ct);
        if (summary is null)
        {
            await _state.ClearAsync(user.TelegramUserId, ct);
            return new BotReply { Text = _localizer.Get(LocaleKeys.DebtNotFound, lang) };
        }

        await _state.SetAsync(user.TelegramUserId, new ConversationState
        {
            Wizard = WizardNames.InstallmentPlan,
            Step = WizardSteps.PlanCount,
            Data =
            {
                ["DebtId"] = debtId.ToString(),
                ["Remaining"] = summary.Remaining.ToString(CultureInfo.InvariantCulture),
                ["Currency"] = summary.Currency.ToString(),
                ["BorrowedOn"] = summary.BorrowedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            }
        }, ct: ct);

        var prompt = CountPrompt(summary, lang);
        if (!prependSteppedBack)
        {
            return prompt;
        }

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n\n" + prompt.Text,
            InlineKeyboard = prompt.InlineKeyboard
        };
    }

    private BotReply CountPrompt(DebtSummary summary, string lang)
    {
        var rows = new List<IReadOnlyList<BotButton>>();
        var counts = new[] { 2, 3, 4, 6, 12 };
        for (var i = 0; i < counts.Length; i += 3)
        {
            var row = new List<BotButton>();
            for (var j = i; j < Math.Min(i + 3, counts.Length); j++)
            {
                var n = counts[j];
                row.Add(new BotButton
                {
                    Text = n.ToString(CultureInfo.InvariantCulture),
                    CallbackData = CallbackData.PlanCountPrefix + n
                });
            }

            rows.Add(row);
        }

        if (summary.HasInstallmentPlan)
        {
            rows.Add(
            [
                new BotButton
                {
                    Text = _localizer.Get(LocaleKeys.PlanClear, lang),
                    CallbackData = CallbackData.PlanClear
                }
            ]);
        }

        return new BotReply
        {
            Text = _localizer.Get(
                LocaleKeys.PlanAskCount,
                lang,
                summary.Remaining,
                summary.Currency),
            InlineKeyboard = rows
        };
    }

    private BotReply AmountPrompt(ConversationState state, string lang, int seq)
    {
        var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
        var currency = state.Data["Currency"];
        var prefill = state.Data.GetValueOrDefault($"Prefill_{seq}") ?? "?";
        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.PlanAskAmount, lang, seq, count, prefill, currency)
        };
    }

    private BotReply DuePrompt(string lang, int seq, int count) => new()
    {
        Text = _localizer.Get(LocaleKeys.PlanAskDueOn, lang, seq, count),
        InlineKeyboard = _ui.DateInline(lang)
    };

    private BotReply ConfirmPrompt(ConversationState state, string lang)
    {
        var count = int.Parse(state.Data["Count"], CultureInfo.InvariantCulture);
        var currency = state.Data["Currency"];
        var sb = new StringBuilder();
        sb.AppendLine(_localizer.Get(LocaleKeys.PlanConfirm, lang));
        for (var i = 1; i <= count; i++)
        {
            sb.AppendLine(_localizer.Get(
                LocaleKeys.PlanItem,
                lang,
                i,
                state.Data[$"Amount_{i}"],
                currency,
                state.Data[$"Due_{i}"],
                _localizer.Get(LocaleKeys.PlanStatusUnpaid, lang)));
        }

        return new BotReply
        {
            Text = sb.ToString().TrimEnd(),
            InlineKeyboard =
            [
                [
                    new BotButton
                    {
                        Text = _localizer.Get(LocaleKeys.Confirm, lang),
                        CallbackData = CallbackData.ConfirmAdd
                    }
                ]
            ]
        };
    }

    private static void ClearPlanDraft(ConversationState state)
    {
        var keys = state.Data.Keys
            .Where(k => k.StartsWith("Amount_", StringComparison.Ordinal)
                        || k.StartsWith("Due_", StringComparison.Ordinal)
                        || k.StartsWith("Prefill_", StringComparison.Ordinal)
                        || k is "Count" or "Index")
            .ToList();
        foreach (var key in keys)
        {
            state.Data.Remove(key);
        }
    }
}
