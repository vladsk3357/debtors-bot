namespace DebtorsBot.Application.Bot;

public static class CallbackData
{
    public const string MenuAdd = "menu:add";
    public const string MenuList = "menu:list";
    public const string MenuPay = "menu:pay";
    public const string MenuHistory = "menu:history";
    public const string MenuFind = "menu:find";
    public const string MenuHealth = "menu:health";
    public const string MenuSettings = "menu:settings";
    public const string CurrencyPrefix = "cur:";
    public const string InterestPrefix = "int:";
    public const string DebtPrefix = "debt:";
    public const string DebtorPrefix = "debtor:";
    public const string HistoryDebtorPrefix = "hist:";
    public const string PayPrefix = "pay:";
    public const string MarkPaidPrefix = "paid:";
    public const string EditPrefix = "edit:";
    public const string EditFieldPrefix = "ef:";
    public const string ConfirmAdd = "add:confirm";
    public const string Cancel = "cancel";
    public const string NavBack = "nav:back";
    public const string SkipNotes = "skip:notes";
    public const string UseDefaultsInterest = "int:defaults";
    public const string PaymentMethodPrefix = "paym:";
    public const string SettingsLanguagePrefix = "set:lang:";
    public const string SettingsCurrencyPrefix = "set:cur:";
    public const string SettingsInterestPrefix = "set:int:";
    public const string SettingsTimezoneMenu = "set:tzmenu";
    public const string SettingsTimezonePrefix = "set:tz:";
    public const string SettingsRemindersMenu = "set:rmmenu";
    public const string SettingsReminderHourPrefix = "set:rh:";
    public const string SettingsRemindersMute = "set:rmute";
    public const string SettingsRemindersUnmute = "set:runmute";
    public const string SettingsLanguageMenu = "set:langmenu";
    public const string SettingsCurrencyMenu = "set:curmenu";
    public const string SettingsInterestMenu = "set:intmenu";
    public const string SettingsBack = "set:back";
    public const string DateToday = "date:today";
    public const string CancelDebtPrefix = "cxl:";
    public const string CancelDebtYesPrefix = "cxl:yes:";
    public const string CancelDebtNoPrefix = "cxl:no:";
    public const string FixPaymentsPrefix = "fixpay:";
    public const string PlanPrefix = "plan:";
    public const string PlanCountPrefix = "planc:";
    public const string PlanClear = "plan:clear";
    public const string PromisedClear = "promised:clear";
    public const string PaymentCorrectionPrefix = "pc:";
    public const string PaymentCorrectionFieldPrefix = "pcf:";
    public const string PaymentCorrectionDeleteYes = "pcd:yes";
    public const string PaymentCorrectionDeleteNo = "pcd:no";
    public const string FindStatusPrefix = "find:status:";
    public const string FindCurrencyPrefix = "find:cur:";
    public const string FindHealthPrefix = "find:health:";
    public const string FindDebtorPrefix = "find:debtor:";
    public const string FindAnyDebtor = "find:anydebtor";
    public const string FindPickDebtor = "find:pickdebtor";
    public const string FindDueFrom = "find:duefrom";
    public const string FindDueTo = "find:dueto";
    public const string FindClearDue = "find:cleardue";
    public const string FindClear = "find:clear";
    public const string FindResults = "find:results";
    public const string FindExport = "find:export";
    public const string FindBackToFilters = "find:filters";
}

public static class WizardNames
{
    public const string AddDebt = "AddDebt";
    public const string EditDebt = "EditDebt";
    public const string RecordPayment = "RecordPayment";
    public const string MarkPaid = "MarkPaid";
    public const string PaymentCorrection = "PaymentCorrection";
    public const string Settings = "Settings";
    public const string FindDebts = "FindDebts";
    public const string InstallmentPlan = "InstallmentPlan";
}

public static class WizardSteps
{
    public const string Debtor = "Debtor";
    public const string Amount = "Amount";
    public const string Currency = "Currency";
    public const string BorrowedOn = "BorrowedOn";
    public const string DueOn = "DueOn";
    public const string PromisedOn = "PromisedOn";
    public const string Interest = "Interest";
    public const string FixedFee = "FixedFee";
    public const string Percent = "Percent";
    public const string Notes = "Notes";
    public const string Confirm = "Confirm";
    public const string SelectDebt = "SelectDebt";
    public const string PaymentAmount = "PaymentAmount";
    public const string PaymentPaidOn = "PaymentPaidOn";
    public const string PaymentMethod = "PaymentMethod";
    public const string PaymentOtherNote = "PaymentOtherNote";
    public const string SelectPayment = "SelectPayment";
    public const string ConfirmDelete = "ConfirmDelete";
    public const string Menu = "Menu";
    public const string PickDebtor = "PickDebtor";
    public const string DueFrom = "DueFrom";
    public const string DueTo = "DueTo";
    public const string Results = "Results";
    public const string PlanCount = "PlanCount";
    public const string PlanAmount = "PlanAmount";
    public const string PlanDueOn = "PlanDueOn";
}
