using DebtorsBot.Application.Localization;

namespace DebtorsBot.Infrastructure.Localization;

public sealed class JsonBotLocalizer : IBotLocalizer
{
    private static readonly Dictionary<string, Dictionary<string, string>> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new(StringComparer.OrdinalIgnoreCase)
        {
            [LocaleKeys.Welcome] = "👋 Welcome to Debtors Bot.\nTrack who owes you money.",
            [LocaleKeys.MainMenu] = "Choose an action:",
            [LocaleKeys.Cancelled] = "✖️ Cancelled.",
            [LocaleKeys.UnknownCommand] = "❓ I didn't understand that. Use the menu or /start.",
            [LocaleKeys.MenuAddDebt] = "➕ Add debt",
            [LocaleKeys.MenuMyDebts] = "📋 My debts",
            [LocaleKeys.MenuRecordPayment] = "💸 Record payment",
            [LocaleKeys.MenuHealth] = "🩺 Health",
            [LocaleKeys.MenuSettings] = "⚙️ Settings",
            [LocaleKeys.AddDebtAskDebtor] = "👤 Who borrowed the money? Tap an existing debtor or send a name / @username.",
            [LocaleKeys.AddDebtAskAmount] = "💰 How much was borrowed? (e.g. 500 or 500.50)",
            [LocaleKeys.TrustHeader] = "Lending advice: {0}",
            [LocaleKeys.TrustUnknown] = "❔ Not enough history",
            [LocaleKeys.TrustWorthIt] = "🟢 Worth lending again",
            [LocaleKeys.TrustCaution] = "🟡 Caution",
            [LocaleKeys.TrustNotRecommended] = "🔴 Not recommended",
            [LocaleKeys.TrustReasonNoHistory] = "No prior debts for this person yet.",
            [LocaleKeys.TrustReasonHasOverdueOpen] = "Has {0} overdue open debt(s).",
            [LocaleKeys.TrustReasonHasOpenDebts] = "Still has {0} open debt(s).",
            [LocaleKeys.TrustReasonLateRepayments] = "Late on {0} past debt(s) (avg {1:0} days late).",
            [LocaleKeys.TrustReasonStrongOnTimeHistory] = "Paid on time on {0}/{1} past debt(s).",
            [LocaleKeys.AddDebtAskCurrency] = "💱 Choose currency:",
            [LocaleKeys.AddDebtAskBorrowedOn] = "📅 When was it borrowed? (yyyy-MM-dd) or tap Today.",
            [LocaleKeys.AddDebtAskDueOn] = "⏰ When should it be returned? (yyyy-MM-dd)",
            [LocaleKeys.AddDebtAskInterest] = "📈 Interest / fee for this debt:",
            [LocaleKeys.AddDebtAskNotes] = "📝 Optional note (or Skip):",
            [LocaleKeys.AddDebtConfirm] = "✅ Confirm debt?\n👤 Debtor: {0}\n💰 Amount: {1} {2}\n📅 Borrowed: {3}\n⏰ Due: {4}\n📈 Interest: {5}",
            [LocaleKeys.AddDebtCreated] = "✅ Saved: {0} owes {1} {2}.",
            [LocaleKeys.InvalidAmount] = "⚠️ Please enter a valid positive amount.",
            [LocaleKeys.InvalidDate] = "⚠️ Please enter a valid date (yyyy-MM-dd).",
            [LocaleKeys.NoOpenDebts] = "✨ You have no open debts.",
            [LocaleKeys.DebtListItem] = "{4}  {0}: {1} {2}\n    📅 due {3}",
            [LocaleKeys.HealthOnTrack] = "🟢 On track",
            [LocaleKeys.HealthAtRisk] = "🟡 At risk",
            [LocaleKeys.HealthOffTrack] = "🔴 Off track",
            [LocaleKeys.HealthSummary] = "🩺 Portfolio health: {0}\n🔴 Off track: {1}\n🟡 At risk: {2}\n🟢 On track: {3}",
            [LocaleKeys.HealthAllClear] = "✅ Nothing needs attention right now.",
            [LocaleKeys.HealthSectionOffTrack] = "🔴 Off track:",
            [LocaleKeys.HealthSectionAtRisk] = "🟡 At risk (due within 3 days):",
            [LocaleKeys.PaymentAskAmount] = "💸 How much was repaid?",
            [LocaleKeys.PaymentAskMethod] = "💳 How was it repaid?",
            [LocaleKeys.PaymentAskOtherNote] = "📝 How exactly was it repaid? (short note)",
            [LocaleKeys.PaymentMethodCash] = "💵 Cash",
            [LocaleKeys.PaymentMethodCard] = "💳 Card",
            [LocaleKeys.PaymentMethodOther] = "📎 Other",
            [LocaleKeys.PaymentRecorded] = "✅ Recorded payment {0} {1} via {2}. Remaining: {3} {4}.",
            [LocaleKeys.PaymentHistoryHeader] = "Payments:",
            [LocaleKeys.PaymentHistoryItem] = "• {0} {1} via {2} ({3})",
            [LocaleKeys.PaymentHistoryItemWithNote] = "• {0} {1} via {2}: {3} ({4})",
            [LocaleKeys.DebtMarkedPaid] = "✅ Marked as paid: {0} (via {1})",
            [LocaleKeys.MarkAsPaid] = "✅ Mark paid",
            [LocaleKeys.EditDebt] = "✏️ Edit",
            [LocaleKeys.EditDebtMenu] = "✏️ Edit debt for {0}\n💰 Principal: {1}\n💳 Remaining: {2} {3}\n📅 Borrowed: {4}\n⏰ Due: {5}\n📈 Interest: {6}\n📝 Notes: {7}\n\nChoose a field:",
            [LocaleKeys.EditFieldAmount] = "💰 Amount",
            [LocaleKeys.EditFieldCurrency] = "💱 Currency",
            [LocaleKeys.EditFieldBorrowed] = "📅 Borrowed",
            [LocaleKeys.EditFieldDue] = "⏰ Due date",
            [LocaleKeys.EditFieldInterest] = "📈 Interest",
            [LocaleKeys.EditFieldNotes] = "📝 Notes",
            [LocaleKeys.EditFieldDebtor] = "👤 Debtor",
            [LocaleKeys.DebtUpdated] = "✅ Updated: {0} — remaining {1} {2}, due {3}.",
            [LocaleKeys.DebtNotEditable] = "🚫 This debt cannot be edited (paid or missing).",
            [LocaleKeys.DebtNotFound] = "🔍 Debt not found.",
            [LocaleKeys.SettingsMenu] = "⚙️ Settings\nLanguage, default currency, default interest.",
            [LocaleKeys.SettingsUpdated] = "✅ Settings updated.",
            [LocaleKeys.ReminderDueSoon] = "🟡 Reminder: {0} owes you {1} {2}. Due in 3 days ({3}).",
            [LocaleKeys.ReminderDueToday] = "🟠 Reminder: {0} owes you {1} {2}. Due today ({3}).",
            [LocaleKeys.ReminderOverdue] = "🔴 Overdue: {0} owes you {1} {2}. Was due {3}.",
            [LocaleKeys.UseDefaults] = "⭐ Use my defaults",
            [LocaleKeys.Skip] = "⏭️ Skip",
            [LocaleKeys.Confirm] = "✅ Confirm",
            [LocaleKeys.Today] = "📌 Today",
            [LocaleKeys.NavBack] = "⬅️ Back",
            [LocaleKeys.NavCancel] = "✖️ Cancel",
            [LocaleKeys.SteppedBack] = "⬅️ Stepped back.",
            [LocaleKeys.NothingToStepBack] = "⬅️ You're at the first step. Tap ✖️ Cancel to exit.",
            [LocaleKeys.InterestNone] = "➖ None",
            [LocaleKeys.InterestFixed] = "💵 Fixed fee",
            [LocaleKeys.InterestPercent] = "📊 Percent",
            [LocaleKeys.AskFixedFee] = "💵 Enter fixed fee amount:",
            [LocaleKeys.AskPercent] = "📊 Enter percent of principal (e.g. 10):",
            [LocaleKeys.LanguageSet] = "✅ Language set to English.",
            [LocaleKeys.CurrencySet] = "✅ Default currency set to {0}.",
            [LocaleKeys.InterestSet] = "✅ Default interest set to {0}."
        },
        ["uk"] = new(StringComparer.OrdinalIgnoreCase)
        {
            [LocaleKeys.Welcome] = "👋 Вітаю в Debtors Bot.\nВідстежуйте, хто вам винен гроші.",
            [LocaleKeys.MainMenu] = "Оберіть дію:",
            [LocaleKeys.Cancelled] = "✖️ Скасовано.",
            [LocaleKeys.UnknownCommand] = "❓ Не зрозумів. Скористайтесь меню або /start.",
            [LocaleKeys.MenuAddDebt] = "➕ Додати борг",
            [LocaleKeys.MenuMyDebts] = "📋 Мої борги",
            [LocaleKeys.MenuRecordPayment] = "💸 Записати оплату",
            [LocaleKeys.MenuHealth] = "🩺 Стан",
            [LocaleKeys.MenuSettings] = "⚙️ Налаштування",
            [LocaleKeys.AddDebtAskDebtor] = "👤 Хто позичив гроші? Натисніть наявного боржника або надішліть ім'я / @username.",
            [LocaleKeys.AddDebtAskAmount] = "💰 Скільки позичили? (напр. 500 або 500.50)",
            [LocaleKeys.TrustHeader] = "Порада щодо позики: {0}",
            [LocaleKeys.TrustUnknown] = "❔ Недостатньо історії",
            [LocaleKeys.TrustWorthIt] = "🟢 Варто позичити знову",
            [LocaleKeys.TrustCaution] = "🟡 Обережно",
            [LocaleKeys.TrustNotRecommended] = "🔴 Не рекомендується",
            [LocaleKeys.TrustReasonNoHistory] = "Ще немає попередніх боргів для цієї людини.",
            [LocaleKeys.TrustReasonHasOverdueOpen] = "Є {0} прострочених відкритих боргів.",
            [LocaleKeys.TrustReasonHasOpenDebts] = "Ще є {0} відкритих боргів.",
            [LocaleKeys.TrustReasonLateRepayments] = "Запізнення по {0} минулих боргах (у середньому {1:0} днів).",
            [LocaleKeys.TrustReasonStrongOnTimeHistory] = "Вчасно погашено {0}/{1} минулих боргів.",
            [LocaleKeys.AddDebtAskCurrency] = "💱 Оберіть валюту:",
            [LocaleKeys.AddDebtAskBorrowedOn] = "📅 Коли позичили? (yyyy-MM-dd) або натисніть Сьогодні.",
            [LocaleKeys.AddDebtAskDueOn] = "⏰ Коли мають повернути? (yyyy-MM-dd)",
            [LocaleKeys.AddDebtAskInterest] = "📈 Відсотки / комісія для цього боргу:",
            [LocaleKeys.AddDebtAskNotes] = "📝 Необов'язкова примітка (або Пропустити):",
            [LocaleKeys.AddDebtConfirm] = "✅ Підтвердити борг?\n👤 Боржник: {0}\n💰 Сума: {1} {2}\n📅 Позичено: {3}\n⏰ Повернути: {4}\n📈 Відсотки: {5}",
            [LocaleKeys.AddDebtCreated] = "✅ Збережено: {0} винен {1} {2}.",
            [LocaleKeys.InvalidAmount] = "⚠️ Введіть коректну додатну суму.",
            [LocaleKeys.InvalidDate] = "⚠️ Введіть коректну дату (yyyy-MM-dd).",
            [LocaleKeys.NoOpenDebts] = "✨ У вас немає відкритих боргів.",
            [LocaleKeys.DebtListItem] = "{4}  {0}: {1} {2}\n    📅 до {3}",
            [LocaleKeys.HealthOnTrack] = "🟢 В нормі",
            [LocaleKeys.HealthAtRisk] = "🟡 Під ризиком",
            [LocaleKeys.HealthOffTrack] = "🔴 Поза планом",
            [LocaleKeys.HealthSummary] = "🩺 Стан портфеля: {0}\n🔴 Поза планом: {1}\n🟡 Під ризиком: {2}\n🟢 В нормі: {3}",
            [LocaleKeys.HealthAllClear] = "✅ Зараз нічого не потребує уваги.",
            [LocaleKeys.HealthSectionOffTrack] = "🔴 Поза планом:",
            [LocaleKeys.HealthSectionAtRisk] = "🟡 Під ризиком (до 3 днів):",
            [LocaleKeys.PaymentAskAmount] = "💸 Скільки повернули?",
            [LocaleKeys.PaymentAskMethod] = "💳 Як повернули?",
            [LocaleKeys.PaymentAskOtherNote] = "📝 Як саме повернули? (коротка примітка)",
            [LocaleKeys.PaymentMethodCash] = "💵 Готівка",
            [LocaleKeys.PaymentMethodCard] = "💳 Картка",
            [LocaleKeys.PaymentMethodOther] = "📎 Інше",
            [LocaleKeys.PaymentRecorded] = "✅ Записано оплату {0} {1} через {2}. Залишок: {3} {4}.",
            [LocaleKeys.PaymentHistoryHeader] = "Оплати:",
            [LocaleKeys.PaymentHistoryItem] = "• {0} {1} через {2} ({3})",
            [LocaleKeys.PaymentHistoryItemWithNote] = "• {0} {1} через {2}: {3} ({4})",
            [LocaleKeys.DebtMarkedPaid] = "✅ Позначено як погашено: {0} (через {1})",
            [LocaleKeys.MarkAsPaid] = "✅ Погашено",
            [LocaleKeys.EditDebt] = "✏️ Редагувати",
            [LocaleKeys.EditDebtMenu] = "✏️ Редагування боргу: {0}\n💰 Сума: {1}\n💳 Залишок: {2} {3}\n📅 Позичено: {4}\n⏰ Повернути: {5}\n📈 Відсотки: {6}\n📝 Примітка: {7}\n\nОберіть поле:",
            [LocaleKeys.EditFieldAmount] = "💰 Сума",
            [LocaleKeys.EditFieldCurrency] = "💱 Валюта",
            [LocaleKeys.EditFieldBorrowed] = "📅 Дата позики",
            [LocaleKeys.EditFieldDue] = "⏰ Повернення",
            [LocaleKeys.EditFieldInterest] = "📈 Відсотки",
            [LocaleKeys.EditFieldNotes] = "📝 Примітка",
            [LocaleKeys.EditFieldDebtor] = "👤 Боржник",
            [LocaleKeys.DebtUpdated] = "✅ Оновлено: {0} — залишок {1} {2}, до {3}.",
            [LocaleKeys.DebtNotEditable] = "🚫 Цей борг не можна редагувати (погашено або не знайдено).",
            [LocaleKeys.DebtNotFound] = "🔍 Борг не знайдено.",
            [LocaleKeys.SettingsMenu] = "⚙️ Налаштування\nМова, валюта за замовчуванням, відсотки.",
            [LocaleKeys.SettingsUpdated] = "✅ Налаштування оновлено.",
            [LocaleKeys.ReminderDueSoon] = "🟡 Нагадування: {0} винен вам {1} {2}. Через 3 дні ({3}).",
            [LocaleKeys.ReminderDueToday] = "🟠 Нагадування: {0} винен вам {1} {2}. Сьогодні ({3}).",
            [LocaleKeys.ReminderOverdue] = "🔴 Прострочено: {0} винен вам {1} {2}. Мало бути {3}.",
            [LocaleKeys.UseDefaults] = "⭐ Мої типові",
            [LocaleKeys.Skip] = "⏭️ Пропустити",
            [LocaleKeys.Confirm] = "✅ Підтвердити",
            [LocaleKeys.Today] = "📌 Сьогодні",
            [LocaleKeys.NavBack] = "⬅️ Назад",
            [LocaleKeys.NavCancel] = "✖️ Скасувати",
            [LocaleKeys.SteppedBack] = "⬅️ Повернено на попередній крок.",
            [LocaleKeys.NothingToStepBack] = "⬅️ Це перший крок. Натисніть ✖️ Скасувати, щоб вийти.",
            [LocaleKeys.InterestNone] = "➖ Без",
            [LocaleKeys.InterestFixed] = "💵 Фікс. комісія",
            [LocaleKeys.InterestPercent] = "📊 Відсоток",
            [LocaleKeys.AskFixedFee] = "💵 Введіть суму фіксованої комісії:",
            [LocaleKeys.AskPercent] = "📊 Введіть відсоток від суми (напр. 10):",
            [LocaleKeys.LanguageSet] = "✅ Мову встановлено на українську.",
            [LocaleKeys.CurrencySet] = "✅ Валюту за замовчуванням встановлено на {0}.",
            [LocaleKeys.InterestSet] = "✅ Типові відсотки: {0}."
        }
    };

    public string Get(string key, string? language, params object[] args)
    {
        var lang = Normalize(language);
        if (!Catalog.TryGetValue(lang, out var dict) || !dict.TryGetValue(key, out var template))
        {
            if (!Catalog["en"].TryGetValue(key, out template))
            {
                return key;
            }
        }

        return args.Length == 0 ? template : string.Format(template, args);
    }

    private static string Normalize(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return "en";
        }

        return language.StartsWith("uk", StringComparison.OrdinalIgnoreCase) ? "uk" : "en";
    }
}
