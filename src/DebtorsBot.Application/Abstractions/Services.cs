using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;

namespace DebtorsBot.Application.Abstractions;

public interface IUserService
{
    Task<Domain.Entities.User> GetOrCreateAsync(long telegramUserId, string? languageCode, CancellationToken ct = default);
    Task UpdateSettingsAsync(long telegramUserId, Action<Domain.Entities.User> update, CancellationToken ct = default);
    Task<Domain.Entities.User?> GetAsync(long telegramUserId, CancellationToken ct = default);
}

public interface IDebtService
{
    Task<Domain.Entities.Debt> CreateDebtAsync(
        long ownerTelegramUserId,
        string displayName,
        string? telegramUsername,
        decimal principal,
        CurrencyCode currency,
        DateOnly borrowedOn,
        DateOnly dueOn,
        InterestType interestType,
        decimal interestRate,
        decimal feeAmount,
        string? notes,
        CancellationToken ct = default);

    Task<IReadOnlyList<DebtSummary>> ListOpenDebtsAsync(long ownerTelegramUserId, CancellationToken ct = default);
    Task<IReadOnlyList<DebtSummary>> SearchDebtsAsync(
        long ownerTelegramUserId,
        DebtSearchFilter filter,
        DateOnly today,
        CancellationToken ct = default);
    Task<IReadOnlyList<DebtSummary>> ListDebtsForDebtorAsync(
        long ownerTelegramUserId,
        Guid debtorId,
        CancellationToken ct = default);
    Task<IReadOnlyList<DebtorListItem>> ListDebtorsAsync(long ownerTelegramUserId, CancellationToken ct = default);
    Task<DebtorListItem?> GetDebtorAsync(long ownerTelegramUserId, Guid debtorId, CancellationToken ct = default);
    Task<DebtSummary?> GetDebtAsync(long ownerTelegramUserId, Guid debtId, CancellationToken ct = default);
    Task<DebtSummary?> RecordPaymentAsync(
        long ownerTelegramUserId,
        Guid debtId,
        decimal amount,
        DateOnly paidOn,
        PaymentMethod method,
        string? note,
        CancellationToken ct = default);
    Task<DebtSummary?> MarkPaidAsync(
        long ownerTelegramUserId,
        Guid debtId,
        DateOnly paidOn,
        PaymentMethod method,
        string? note,
        CancellationToken ct = default);
    Task<DebtSummary?> UpdateDebtAsync(long ownerTelegramUserId, Guid debtId, DebtUpdate update, CancellationToken ct = default);
    Task<DebtSummary?> CancelDebtAsync(long ownerTelegramUserId, Guid debtId, CancellationToken ct = default);
    Task<DebtSummary?> SetPromisedOnAsync(
        long ownerTelegramUserId,
        Guid debtId,
        DateOnly? promisedOn,
        CancellationToken ct = default);
    Task<DebtSummary?> ReplaceInstallmentPlanAsync(
        long ownerTelegramUserId,
        Guid debtId,
        IReadOnlyList<InstallmentPlanItem> installments,
        CancellationToken ct = default);
    Task<DebtSummary?> ClearInstallmentPlanAsync(
        long ownerTelegramUserId,
        Guid debtId,
        CancellationToken ct = default);
    Task<DebtSummary?> UpdatePaymentAsync(
        long ownerTelegramUserId,
        Guid paymentId,
        PaymentUpdate update,
        CancellationToken ct = default);
    Task<DebtSummary?> DeletePaymentAsync(long ownerTelegramUserId, Guid paymentId, CancellationToken ct = default);
    Task<IReadOnlyList<DebtReminderCandidate>> GetReminderCandidatesAsync(
        DateTimeOffset utcNow,
        CancellationToken ct = default);
    Task<bool> TryLogReminderAsync(Guid debtId, ReminderKind kind, DateOnly reminderDate, CancellationToken ct = default);
    Task<LendingTrustAdvice> GetLendingTrustAsync(
        long ownerTelegramUserId,
        string displayName,
        string? telegramUsername,
        DateOnly today,
        CancellationToken ct = default);
}

public enum DebtStatusScope
{
    All = 0,
    OpenActive = 1,
    Paid = 2,
    Cancelled = 3
}

public sealed record DebtSearchFilter(
    DebtStatusScope Status = DebtStatusScope.OpenActive,
    CurrencyCode? Currency = null,
    DebtTrackHealth? Health = null,
    Guid? DebtorId = null,
    DateOnly? DueFrom = null,
    DateOnly? DueTo = null);

public sealed record DebtorListItem(Guid Id, string DisplayName, string? TelegramUsername);

public sealed record PaymentLine(
    Guid Id,
    decimal Amount,
    DateTimeOffset PaidAt,
    PaymentMethod Method,
    string? Note);

public sealed record InstallmentPlanItem(decimal Amount, DateOnly DueOn);

public sealed record InstallmentLine(
    int Sequence,
    decimal Amount,
    DateOnly DueOn,
    InstallmentProgressStatus Status,
    decimal Allocated);

public enum DebtScheduleSource
{
    Contractual = 0,
    Promised = 1,
    Installment = 2
}

public sealed record PaymentUpdate(
    decimal? Amount = null,
    DateOnly? PaidOn = null,
    PaymentMethod? Method = null,
    string? Note = null,
    bool UpdateNote = false);

public sealed record DebtSummary(
    Guid Id,
    string DebtorDisplayName,
    string? DebtorUsername,
    decimal Principal,
    decimal TotalOwed,
    decimal Remaining,
    CurrencyCode Currency,
    DateOnly BorrowedOn,
    DateOnly DueOn,
    DateOnly? PromisedOn,
    DateOnly EffectiveDueOn,
    DebtScheduleSource ScheduleSource,
    bool HasInstallmentPlan,
    DateOnly? NextInstallmentDueOn,
    decimal? NextInstallmentAmount,
    DebtStatus Status,
    InterestType InterestType,
    decimal InterestRate,
    decimal FeeAmount,
    string? Notes,
    DebtTrackHealth TrackHealth,
    IReadOnlyList<PaymentLine> Payments,
    IReadOnlyList<InstallmentLine> Installments);

public sealed record DebtUpdate(
    decimal? Principal = null,
    CurrencyCode? Currency = null,
    DateOnly? BorrowedOn = null,
    DateOnly? DueOn = null,
    InterestType? InterestType = null,
    decimal? InterestRate = null,
    decimal? FeeAmount = null,
    string? Notes = null,
    bool UpdateNotes = false,
    string? DebtorDisplayName = null,
    string? DebtorTelegramUsername = null,
    bool UpdateDebtorUsername = false);

public sealed record DebtReminderCandidate(
    Guid DebtId,
    long OwnerTelegramUserId,
    string? OwnerLanguage,
    string OwnerTimeZone,
    string DebtorDisplayName,
    decimal Remaining,
    CurrencyCode Currency,
    DateOnly DueOn,
    DebtScheduleSource ScheduleSource,
    DateOnly LocalToday,
    ReminderKind Kind);
