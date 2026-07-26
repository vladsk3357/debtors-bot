using DebtorsBot.Application.Abstractions;
using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class SettingsUi
{
    private readonly IUserService _users;
    private readonly IBotLocalizer _localizer;
    private readonly BotUi _ui;
    private readonly SettingsInterestWizard _interest;

    public SettingsUi(
        IUserService users,
        IBotLocalizer localizer,
        BotUi ui,
        SettingsInterestWizard interest)
    {
        _users = users;
        _localizer = localizer;
        _ui = ui;
        _interest = interest;
    }

    public BotReply RootMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(
            LocaleKeys.SettingsMenu,
            lang,
            user.TimeZone,
            user.ReminderHourLocal,
            user.RemindersMuted
                ? _localizer.Get(LocaleKeys.SettingsStatusMuted, lang)
                : _localizer.Get(LocaleKeys.SettingsStatusActive, lang),
            _interest.FormatDefaultInterest(user, lang)),
        InlineKeyboard = SettingsKeyboards.Root(_localizer, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    public Task<BotReply> ContinueInterestAsync(
        Domain.Entities.User user,
        string lang,
        ConversationState state,
        BotUpdate update,
        CancellationToken ct) =>
        _interest.ContinueAsync(user, lang, state, update, ct);

    public Task<BotReply> StepBackInterestAsync(Domain.Entities.User user, string lang, CancellationToken ct) =>
        _interest.StepBackAsync(user, lang, ct);

    public async Task<BotReply?> TryHandleCallbackAsync(
        Domain.Entities.User user,
        string lang,
        string data,
        CancellationToken ct)
    {
        if (data is CallbackData.MenuSettings or CallbackData.SettingsBack)
        {
            return RootMenu(user, lang);
        }

        if (data == CallbackData.SettingsLanguageMenu)
        {
            return LanguageMenu(lang);
        }

        if (data == CallbackData.SettingsCurrencyMenu)
        {
            return CurrencyMenu(lang);
        }

        if (data == CallbackData.SettingsInterestMenu)
        {
            return _interest.InterestTypeMenu(user, lang);
        }

        if (data == CallbackData.SettingsTimezoneMenu)
        {
            return TimezoneMenu(user, lang);
        }

        if (data == CallbackData.SettingsRemindersMenu)
        {
            return RemindersMenu(user, lang);
        }

        if (data.StartsWith(CallbackData.SettingsLanguagePrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsLanguagePrefix.Length..];
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.Language = code, ct);
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.LanguageSet, code),
                ReplyKeyboard = _ui.MainReplyKeyboard(code)
            };
        }

        if (data.StartsWith(CallbackData.SettingsCurrencyPrefix, StringComparison.Ordinal))
        {
            var code = data[CallbackData.SettingsCurrencyPrefix.Length..];
            if (Enum.TryParse<CurrencyCode>(code, true, out var currency))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.DefaultCurrency = currency, ct);
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.CurrencySet, lang, code.ToUpperInvariant()),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsInterestPrefix, StringComparison.Ordinal))
        {
            return await HandleInterestChoiceAsync(user, lang, data, ct);
        }

        if (data.StartsWith(CallbackData.SettingsTimezonePrefix, StringComparison.Ordinal))
        {
            var tz = data[CallbackData.SettingsTimezonePrefix.Length..];
            if (SettingsTimeZones.IsAllowed(tz))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.TimeZone = tz, ct);
                user.TimeZone = tz;
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsTimezoneSet, lang, user.TimeZone),
                InlineKeyboard = TimezoneRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data.StartsWith(CallbackData.SettingsReminderHourPrefix, StringComparison.Ordinal))
        {
            var hourText = data[CallbackData.SettingsReminderHourPrefix.Length..];
            if (int.TryParse(hourText, out var hour) && hour is >= 0 and <= 23
                && SettingsTimeZones.ReminderHourPresets.Contains(hour))
            {
                await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.ReminderHourLocal = hour, ct);
                user.ReminderHourLocal = hour;
            }

            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsReminderHourSet, lang, user.ReminderHourLocal),
                InlineKeyboard = RemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data == CallbackData.SettingsRemindersMute)
        {
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.RemindersMuted = true, ct);
            user.RemindersMuted = true;
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsRemindersMuted, lang),
                InlineKeyboard = RemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        if (data == CallbackData.SettingsRemindersUnmute)
        {
            await _users.UpdateSettingsAsync(user.TelegramUserId, u => u.RemindersMuted = false, ct);
            user.RemindersMuted = false;
            return new BotReply
            {
                Text = _localizer.Get(LocaleKeys.SettingsRemindersUnmuted, lang),
                InlineKeyboard = RemindersRows(user, lang),
                ReplyKeyboard = _ui.MainReplyKeyboard(lang)
            };
        }

        return null;
    }

    private async Task<BotReply> HandleInterestChoiceAsync(
        Domain.Entities.User user,
        string lang,
        string data,
        CancellationToken ct)
    {
        var code = data[CallbackData.SettingsInterestPrefix.Length..];
        if (!Enum.TryParse<InterestType>(code, true, out var interest))
        {
            return _interest.InterestTypeMenu(user, lang);
        }

        if (interest == InterestType.FixedFee)
        {
            return await _interest.BeginFixedFeeAsync(user, lang, ct);
        }

        if (interest == InterestType.PercentOfPrincipal)
        {
            return await _interest.BeginPercentAsync(user, lang, ct);
        }

        await _users.UpdateSettingsAsync(
            user.TelegramUserId,
            u =>
            {
                u.DefaultInterestType = InterestType.None;
                u.DefaultFeeAmount = 0m;
                u.DefaultInterestRate = 0m;
            },
            ct);
        user.DefaultInterestType = InterestType.None;
        user.DefaultFeeAmount = 0m;
        user.DefaultInterestRate = 0m;

        return new BotReply
        {
            Text = _localizer.Get(LocaleKeys.InterestSet, lang, _interest.FormatDefaultInterest(user, lang)),
            InlineKeyboard = SettingsKeyboards.Root(_localizer, lang),
            ReplyKeyboard = _ui.MainReplyKeyboard(lang)
        };
    }

    private BotReply LanguageMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsLanguage, lang),
        InlineKeyboard =
        [
            [
                new BotButton { Text = "English", CallbackData = CallbackData.SettingsLanguagePrefix + "en" },
                new BotButton { Text = "Українська", CallbackData = CallbackData.SettingsLanguagePrefix + "uk" },
                new BotButton { Text = "Суржик", CallbackData = CallbackData.SettingsLanguagePrefix + "sur" }
            ],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ],
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply CurrencyMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsCurrency, lang),
        InlineKeyboard =
        [
            [
                new BotButton { Text = "₴ UAH", CallbackData = CallbackData.SettingsCurrencyPrefix + "UAH" },
                new BotButton { Text = "€ EUR", CallbackData = CallbackData.SettingsCurrencyPrefix + "EUR" },
                new BotButton { Text = "$ USD", CallbackData = CallbackData.SettingsCurrencyPrefix + "USD" }
            ],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ],
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply TimezoneMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SettingsTimezoneMenu, lang, user.TimeZone),
        InlineKeyboard = TimezoneRows(user, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private BotReply RemindersMenu(Domain.Entities.User user, string lang) => new()
    {
        Text = _localizer.Get(
            LocaleKeys.SettingsRemindersMenu,
            lang,
            user.ReminderHourLocal,
            user.RemindersMuted
                ? _localizer.Get(LocaleKeys.SettingsStatusMuted, lang)
                : _localizer.Get(LocaleKeys.SettingsStatusActive, lang)),
        InlineKeyboard = RemindersRows(user, lang),
        ReplyKeyboard = _ui.MainReplyKeyboard(lang)
    };

    private List<List<BotButton>> TimezoneRows(Domain.Entities.User user, string lang)
    {
        var rows = new List<List<BotButton>>();
        var current = new List<BotButton>();
        foreach (var (id, label) in SettingsTimeZones.Options)
        {
            var mark = string.Equals(user.TimeZone, id, StringComparison.Ordinal) ? "✓ " : "";
            current.Add(new BotButton
            {
                Text = mark + label,
                CallbackData = CallbackData.SettingsTimezonePrefix + id
            });
            if (current.Count < 3)
            {
                continue;
            }

            rows.Add(current);
            current = [];
        }

        if (current.Count > 0)
        {
            rows.Add(current);
        }

        rows.Add([new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]);
        return rows;
    }

    private List<List<BotButton>> RemindersRows(Domain.Entities.User user, string lang)
    {
        var hourRow = SettingsTimeZones.ReminderHourPresets
            .Select(h => new BotButton
            {
                Text = (user.ReminderHourLocal == h ? "✓ " : "") + $"{h:00}:00",
                CallbackData = CallbackData.SettingsReminderHourPrefix + h
            })
            .ToList();

        var muteCallback = user.RemindersMuted
            ? CallbackData.SettingsRemindersUnmute
            : CallbackData.SettingsRemindersMute;
        var muteLabel = user.RemindersMuted
            ? _localizer.Get(LocaleKeys.SettingsMuteOff, lang)
            : _localizer.Get(LocaleKeys.SettingsMuteOn, lang);

        return
        [
            hourRow.Take(3).ToList(),
            hourRow.Skip(3).ToList(),
            [new BotButton { Text = muteLabel, CallbackData = muteCallback }],
            [new BotButton { Text = _localizer.Get(LocaleKeys.SettingsBack, lang), CallbackData = CallbackData.SettingsBack }]
        ];
    }
}
