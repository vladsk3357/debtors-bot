using DebtorsBot.Application.Localization;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Application.Bot;

public sealed class BotUi
{
    private readonly IBotLocalizer _localizer;

    public BotUi(IBotLocalizer localizer)
    {
        _localizer = localizer;
    }

    public IReadOnlyList<IReadOnlyList<string>> MainReplyKeyboard(string lang) =>
    [
        [_localizer.Get(LocaleKeys.MenuAddDebt, lang), _localizer.Get(LocaleKeys.MenuMyDebts, lang)],
        [_localizer.Get(LocaleKeys.MenuRecordPayment, lang), _localizer.Get(LocaleKeys.MenuHistory, lang)],
        [_localizer.Get(LocaleKeys.MenuFind, lang), _localizer.Get(LocaleKeys.MenuHealth, lang)],
        [_localizer.Get(LocaleKeys.MenuSettings, lang)]
    ];

    public IReadOnlyList<IReadOnlyList<string>> WizardReplyKeyboard(string lang) =>
    [
        [_localizer.Get(LocaleKeys.NavBack, lang), _localizer.Get(LocaleKeys.NavCancel, lang)],
        [_localizer.Get(LocaleKeys.MenuAddDebt, lang), _localizer.Get(LocaleKeys.MenuMyDebts, lang)],
        [_localizer.Get(LocaleKeys.MenuRecordPayment, lang), _localizer.Get(LocaleKeys.MenuHistory, lang)],
        [_localizer.Get(LocaleKeys.MenuFind, lang), _localizer.Get(LocaleKeys.MenuHealth, lang)],
        [_localizer.Get(LocaleKeys.MenuSettings, lang)]
    ];

    public IReadOnlyList<IReadOnlyList<BotButton>> CurrencyKeyboard() =>
    [
        [
            new BotButton { Text = "₴ UAH", CallbackData = CallbackData.CurrencyPrefix + "UAH" },
            new BotButton { Text = "€ EUR", CallbackData = CallbackData.CurrencyPrefix + "EUR" },
            new BotButton { Text = "$ USD", CallbackData = CallbackData.CurrencyPrefix + "USD" }
        ]
    ];

    public IReadOnlyList<IReadOnlyList<BotButton>> InterestKeyboard(string lang) =>
    [
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.UseDefaults, lang), CallbackData = CallbackData.UseDefaultsInterest }
        ],
        [
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestNone, lang), CallbackData = CallbackData.InterestPrefix + InterestType.None },
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestFixed, lang), CallbackData = CallbackData.InterestPrefix + InterestType.FixedFee },
            new BotButton { Text = _localizer.Get(LocaleKeys.InterestPercent, lang), CallbackData = CallbackData.InterestPrefix + InterestType.PercentOfPrincipal }
        ]
    ];

    public IReadOnlyList<IReadOnlyList<BotButton>> DateInline(string lang) =>
    [
        [new BotButton { Text = _localizer.Get(LocaleKeys.Today, lang), CallbackData = CallbackData.DateToday }]
    ];

    public IReadOnlyList<IReadOnlyList<BotButton>> WithBackInline(
        string lang,
        IReadOnlyList<IReadOnlyList<BotButton>>? rows)
    {
        var backRow = new[]
        {
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.NavBack, lang),
                CallbackData = CallbackData.NavBack
            }
        };

        if (rows is null || rows.Count == 0)
        {
            return [backRow];
        }

        return new[] { backRow }.Concat(rows).ToList();
    }

    public BotReply AttachWizardChrome(string lang, BotReply reply)
    {
        var hasBack = reply.InlineKeyboard?
            .SelectMany(static row => row)
            .Any(static b => b.CallbackData == CallbackData.NavBack) == true;

        return new BotReply
        {
            Text = reply.Text,
            InlineKeyboard = hasBack ? reply.InlineKeyboard : WithBackInline(lang, reply.InlineKeyboard),
            ReplyKeyboard = WizardReplyKeyboard(lang),
            RemoveReplyKeyboard = reply.RemoveReplyKeyboard,
            Document = reply.Document
        };
    }

    public BotReply WithWizardChrome(
        string lang,
        string text,
        IReadOnlyList<IReadOnlyList<BotButton>>? inline = null) =>
        new()
        {
            Text = text,
            InlineKeyboard = WithBackInline(lang, inline),
            ReplyKeyboard = WizardReplyKeyboard(lang)
        };

    public IReadOnlyList<IReadOnlyList<BotButton>> PaymentMethodKeyboard(string lang) =>
    [
        [
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodCash, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Cash
            },
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodCard, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Card
            },
            new BotButton
            {
                Text = _localizer.Get(LocaleKeys.PaymentMethodOther, lang),
                CallbackData = CallbackData.PaymentMethodPrefix + PaymentMethod.Other
            }
        ]
    ];

    public string PaymentMethodLabel(PaymentMethod method, string lang) =>
        method switch
        {
            PaymentMethod.Cash => _localizer.Get(LocaleKeys.PaymentMethodCash, lang),
            PaymentMethod.Card => _localizer.Get(LocaleKeys.PaymentMethodCard, lang),
            PaymentMethod.Other => _localizer.Get(LocaleKeys.PaymentMethodOther, lang),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };

    public string FormatPaymentMethod(PaymentMethod method, string? note, string lang)
    {
        var label = PaymentMethodLabel(method, lang);
        return method == PaymentMethod.Other && !string.IsNullOrWhiteSpace(note)
            ? $"{label}: {note.Trim()}"
            : label;
    }

    public static bool TryParsePaymentMethod(BotUpdate update, out PaymentMethod method)
    {
        method = default;
        if (update.CallbackData?.StartsWith(CallbackData.PaymentMethodPrefix, StringComparison.Ordinal) != true)
        {
            return false;
        }

        return Enum.TryParse(update.CallbackData[CallbackData.PaymentMethodPrefix.Length..], true, out method);
    }

    public BotReply NotesPrompt(string lang) => WithWizardChrome(
        lang,
        _localizer.Get(LocaleKeys.AddDebtAskNotes, lang),
        [
            [new BotButton { Text = _localizer.Get(LocaleKeys.Skip, lang), CallbackData = CallbackData.SkipNotes }]
        ]);

    public BotReply Welcome(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Welcome, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    public BotReply Cancelled(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.Cancelled, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    public BotReply SteppedBackToMenu(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.SteppedBack, lang) + "\n" + _localizer.Get(LocaleKeys.MainMenu, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };

    public BotReply UnknownCommand(string lang) => new()
    {
        Text = _localizer.Get(LocaleKeys.UnknownCommand, lang),
        ReplyKeyboard = MainReplyKeyboard(lang)
    };
}
