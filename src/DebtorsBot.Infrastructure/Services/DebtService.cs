using DebtorsBot.Application.Abstractions;
using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using DebtorsBot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DebtorsBot.Infrastructure.Services;

public sealed class UserService : IUserService
{
    private readonly AppDbContext _db;

    public UserService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<User> GetOrCreateAsync(long telegramUserId, string? languageCode, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId, ct);
        if (user is not null)
        {
            return user;
        }

        user = new User
        {
            TelegramUserId = telegramUserId,
            Language = NormalizeLanguage(languageCode)
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<User?> GetAsync(long telegramUserId, CancellationToken ct = default) =>
        await _db.Users.FirstOrDefaultAsync(u => u.TelegramUserId == telegramUserId, ct);

    public async Task UpdateSettingsAsync(long telegramUserId, Action<User> update, CancellationToken ct = default)
    {
        var user = await GetOrCreateAsync(telegramUserId, null, ct);
        update(user);
        await _db.SaveChangesAsync(ct);
    }

    private static string? NormalizeLanguage(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return "uk";
        }

        return languageCode.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
    }
}

public sealed class DebtService : IDebtService
{
    private readonly AppDbContext _db;

    public DebtService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<Debt> CreateDebtAsync(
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
        CancellationToken ct = default)
    {
        var debtor = await FindDebtorAsync(ownerTelegramUserId, displayName, telegramUsername, ct);
        if (debtor is null)
        {
            debtor = new Debtor
            {
                OwnerTelegramUserId = ownerTelegramUserId,
                DisplayName = displayName.Trim(),
                TelegramUsername = string.IsNullOrWhiteSpace(telegramUsername)
                    ? null
                    : telegramUsername.Trim().TrimStart('@')
            };
            _db.Debtors.Add(debtor);
        }
        else
        {
            debtor.DisplayName = displayName.Trim();
            if (!string.IsNullOrWhiteSpace(telegramUsername))
            {
                debtor.TelegramUsername = telegramUsername.Trim().TrimStart('@');
            }
        }

        var debt = new Debt
        {
            OwnerTelegramUserId = ownerTelegramUserId,
            Debtor = debtor,
            Principal = principal,
            Currency = currency,
            BorrowedOn = borrowedOn,
            DueOn = dueOn,
            InterestType = interestType,
            InterestRate = interestRate,
            FeeAmount = feeAmount,
            Notes = notes,
            Status = DebtStatus.Open
        };

        _db.Debts.Add(debt);
        await _db.SaveChangesAsync(ct);
        return debt;
    }

    public async Task<IReadOnlyList<DebtSummary>> ListOpenDebtsAsync(long ownerTelegramUserId, CancellationToken ct = default)
    {
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        var debts = await OpenDebtsQuery(ownerTelegramUserId)
            .OrderBy(d => d.DueOn)
            .ToListAsync(ct);

        return debts
            .Select(d => ToSummary(d, today))
            .OrderBy(d => d.EffectiveDueOn)
            .ToList();
    }

    public async Task<IReadOnlyList<DebtSummary>> SearchDebtsAsync(
        long ownerTelegramUserId,
        DebtSearchFilter filter,
        DateOnly today,
        CancellationToken ct = default)
    {
        var query = DebtsWithDetailsQuery(ownerTelegramUserId);

        query = filter.Status switch
        {
            DebtStatusScope.All => query,
            DebtStatusScope.OpenActive => query.Where(d =>
                d.Status == DebtStatus.Open || d.Status == DebtStatus.PartiallyPaid),
            DebtStatusScope.Paid => query.Where(d => d.Status == DebtStatus.Paid),
            DebtStatusScope.Cancelled => query.Where(d => d.Status == DebtStatus.Cancelled),
            _ => throw new ArgumentOutOfRangeException(nameof(filter.Status), filter.Status, null)
        };

        if (filter.Currency is { } currency)
        {
            query = query.Where(d => d.Currency == currency);
        }

        if (filter.DebtorId is { } debtorId)
        {
            query = query.Where(d => d.DebtorId == debtorId);
        }

        var debts = await query
            .OrderBy(d => d.DueOn)
            .ThenByDescending(d => d.BorrowedOn)
            .ToListAsync(ct);

        IEnumerable<DebtSummary> summaries = debts.Select(d => ToSummary(d, today));

        if (filter.DueFrom is { } dueFrom)
        {
            summaries = summaries.Where(s => s.EffectiveDueOn >= dueFrom);
        }

        if (filter.DueTo is { } dueTo)
        {
            summaries = summaries.Where(s => s.EffectiveDueOn <= dueTo);
        }

        if (filter.Health is { } health)
        {
            summaries = summaries.Where(s => s.TrackHealth == health);
        }

        return summaries
            .OrderBy(s => s.EffectiveDueOn)
            .ThenByDescending(s => s.BorrowedOn)
            .ToList();
    }

    public async Task<IReadOnlyList<DebtSummary>> ListDebtsForDebtorAsync(
        long ownerTelegramUserId,
        Guid debtorId,
        CancellationToken ct = default)
    {
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        var debts = await DebtsWithDetailsQuery(ownerTelegramUserId)
            .Where(d => d.DebtorId == debtorId)
            .OrderByDescending(d => d.BorrowedOn)
            .ThenByDescending(d => d.DueOn)
            .ToListAsync(ct);

        return debts.Select(d => ToSummary(d, today)).ToList();
    }

    public async Task<IReadOnlyList<DebtorListItem>> ListDebtorsAsync(long ownerTelegramUserId, CancellationToken ct = default)
    {
        return await _db.Debtors
            .AsNoTracking()
            .Where(d => d.OwnerTelegramUserId == ownerTelegramUserId)
            .OrderBy(d => d.DisplayName)
            .Select(d => new DebtorListItem(d.Id, d.DisplayName, d.TelegramUsername))
            .ToListAsync(ct);
    }

    public async Task<DebtorListItem?> GetDebtorAsync(long ownerTelegramUserId, Guid debtorId, CancellationToken ct = default)
    {
        return await _db.Debtors
            .AsNoTracking()
            .Where(d => d.Id == debtorId && d.OwnerTelegramUserId == ownerTelegramUserId)
            .Select(d => new DebtorListItem(d.Id, d.DisplayName, d.TelegramUsername))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<DebtSummary?> GetDebtAsync(long ownerTelegramUserId, Guid debtId, CancellationToken ct = default)
    {
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        var debt = await DebtsWithDetailsQuery(ownerTelegramUserId)
            .FirstOrDefaultAsync(d => d.Id == debtId, ct);

        return debt is null ? null : ToSummary(debt, today);
    }

    public async Task<DebtSummary?> RecordPaymentAsync(
        long ownerTelegramUserId,
        Guid debtId,
        decimal amount,
        DateOnly paidOn,
        PaymentMethod method,
        string? note,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is DebtStatus.Cancelled or DebtStatus.Paid)
        {
            return null;
        }

        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        var payment = new Payment
        {
            DebtId = debt.Id,
            Amount = amount,
            PaidAt = ToPaidAt(paidOn, today),
            Method = method,
            Note = note
        };
        debt.Payments.Add(payment);
        _db.Payments.Add(payment);

        debt.Status = DebtBalanceCalculator.ResolveStatus(debt);
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> MarkPaidAsync(
        long ownerTelegramUserId,
        Guid debtId,
        DateOnly paidOn,
        PaymentMethod method,
        string? note,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status == DebtStatus.Cancelled)
        {
            return null;
        }

        var ownerToday = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        var remaining = DebtBalanceCalculator.Remaining(debt);
        if (remaining > 0)
        {
            var payment = new Payment
            {
                DebtId = debt.Id,
                Amount = remaining,
                PaidAt = ToPaidAt(paidOn, ownerToday),
                Method = method,
                Note = string.IsNullOrWhiteSpace(note) ? "Marked paid" : note.Trim()
            };
            debt.Payments.Add(payment);
            _db.Payments.Add(payment);
        }

        debt.Status = DebtStatus.Paid;
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ToSummary(debt, ownerToday);
    }

    private static DateTimeOffset ToPaidAt(DateOnly paidOn, DateOnly ownerLocalToday)
    {
        return paidOn == ownerLocalToday
            ? DateTimeOffset.UtcNow
            : new DateTimeOffset(paidOn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    }

    public async Task<DebtSummary?> UpdateDebtAsync(
        long ownerTelegramUserId,
        Guid debtId,
        DebtUpdate update,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is DebtStatus.Cancelled or DebtStatus.Paid)
        {
            return null;
        }

        if (update.Principal is { } principal)
        {
            if (principal <= 0)
            {
                return null;
            }

            debt.Principal = principal;
        }

        if (update.Currency is { } currency)
        {
            debt.Currency = currency;
        }

        if (update.BorrowedOn is { } borrowedOn)
        {
            debt.BorrowedOn = borrowedOn;
        }

        if (update.DueOn is { } dueOn)
        {
            debt.DueOn = dueOn;
        }

        if (update.InterestType is { } interestType)
        {
            debt.InterestType = interestType;
        }

        if (update.InterestRate is { } interestRate)
        {
            debt.InterestRate = interestRate;
        }

        if (update.FeeAmount is { } feeAmount)
        {
            debt.FeeAmount = feeAmount;
        }

        if (update.UpdateNotes)
        {
            debt.Notes = string.IsNullOrWhiteSpace(update.Notes) ? null : update.Notes.Trim();
        }

        if (!string.IsNullOrWhiteSpace(update.DebtorDisplayName))
        {
            debt.Debtor.DisplayName = update.DebtorDisplayName.Trim();
        }

        if (update.UpdateDebtorUsername)
        {
            var username = update.DebtorTelegramUsername?.Trim().TrimStart('@');
            debt.Debtor.TelegramUsername = string.IsNullOrWhiteSpace(username) ? null : username;
            if (!string.IsNullOrWhiteSpace(username) && string.IsNullOrWhiteSpace(update.DebtorDisplayName))
            {
                debt.Debtor.DisplayName = username;
            }
        }

        debt.Status = DebtBalanceCalculator.ResolveStatus(debt);
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> CancelDebtAsync(
        long ownerTelegramUserId,
        Guid debtId,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is not (DebtStatus.Open or DebtStatus.PartiallyPaid))
        {
            return null;
        }

        debt.Status = DebtStatus.Cancelled;
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> SetPromisedOnAsync(
        long ownerTelegramUserId,
        Guid debtId,
        DateOnly? promisedOn,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is not (DebtStatus.Open or DebtStatus.PartiallyPaid))
        {
            return null;
        }

        if (debt.Installments.Count > 0)
        {
            return null;
        }

        if (promisedOn is { } date && date < debt.BorrowedOn)
        {
            return null;
        }

        debt.PromisedOn = promisedOn;
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> ReplaceInstallmentPlanAsync(
        long ownerTelegramUserId,
        Guid debtId,
        IReadOnlyList<InstallmentPlanItem> installments,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is not (DebtStatus.Open or DebtStatus.PartiallyPaid))
        {
            return null;
        }

        var remaining = DebtBalanceCalculator.Remaining(debt);
        var planRows = installments
            .Select((item, index) => (Sequence: index + 1, item.Amount, item.DueOn))
            .ToList();

        if (!DebtSchedule.TryValidatePlan(planRows, remaining, debt.BorrowedOn, out _))
        {
            return null;
        }

        _db.DebtInstallments.RemoveRange(debt.Installments);
        debt.Installments.Clear();
        debt.PromisedOn = null;

        foreach (var row in planRows)
        {
            var installment = new DebtInstallment
            {
                DebtId = debt.Id,
                Sequence = row.Sequence,
                Amount = row.Amount,
                DueOn = row.DueOn
            };
            debt.Installments.Add(installment);
            _db.DebtInstallments.Add(installment);
        }

        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> ClearInstallmentPlanAsync(
        long ownerTelegramUserId,
        Guid debtId,
        CancellationToken ct = default)
    {
        var debt = await TrackedDebtWithDetailsAsync(ownerTelegramUserId, debtId, ct);

        if (debt is null || debt.Status is not (DebtStatus.Open or DebtStatus.PartiallyPaid))
        {
            return null;
        }

        if (debt.Installments.Count == 0)
        {
            var todayNoop = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
            return ToSummary(debt, todayNoop);
        }

        _db.DebtInstallments.RemoveRange(debt.Installments);
        debt.Installments.Clear();
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> UpdatePaymentAsync(
        long ownerTelegramUserId,
        Guid paymentId,
        PaymentUpdate update,
        CancellationToken ct = default)
    {
        var payment = await _db.Payments
            .Include(p => p.Debt)
            .ThenInclude(d => d.Debtor)
            .Include(p => p.Debt)
            .ThenInclude(d => d.Payments)
            .Include(p => p.Debt)
            .ThenInclude(d => d.Installments)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Debt.OwnerTelegramUserId == ownerTelegramUserId, ct);

        if (payment is null || payment.Debt.Status == DebtStatus.Cancelled)
        {
            return null;
        }

        var debt = payment.Debt;
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);

        if (update.Amount is { } amount)
        {
            if (amount <= 0)
            {
                return null;
            }

            payment.Amount = amount;
        }

        if (update.PaidOn is { } paidOn)
        {
            if (paidOn > today)
            {
                return null;
            }

            payment.PaidAt = ToPaidAt(paidOn, today);
        }

        if (update.Method is { } method)
        {
            payment.Method = method;
        }

        if (update.UpdateNote)
        {
            payment.Note = string.IsNullOrWhiteSpace(update.Note) ? null : update.Note.Trim();
        }

        debt.Status = DebtBalanceCalculator.ResolveStatus(debt);
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ToSummary(debt, today);
    }

    public async Task<DebtSummary?> DeletePaymentAsync(
        long ownerTelegramUserId,
        Guid paymentId,
        CancellationToken ct = default)
    {
        var payment = await _db.Payments
            .Include(p => p.Debt)
            .ThenInclude(d => d.Debtor)
            .Include(p => p.Debt)
            .ThenInclude(d => d.Payments)
            .Include(p => p.Debt)
            .ThenInclude(d => d.Installments)
            .FirstOrDefaultAsync(p => p.Id == paymentId && p.Debt.OwnerTelegramUserId == ownerTelegramUserId, ct);

        if (payment is null || payment.Debt.Status == DebtStatus.Cancelled)
        {
            return null;
        }

        var debt = payment.Debt;
        debt.Payments.Remove(payment);
        _db.Payments.Remove(payment);
        debt.Status = DebtBalanceCalculator.ResolveStatus(debt);
        debt.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        var today = await GetOwnerLocalTodayAsync(ownerTelegramUserId, ct);
        return ToSummary(debt, today);
    }

    public async Task<IReadOnlyList<DebtReminderCandidate>> GetReminderCandidatesAsync(
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        var openStatuses = new[] { DebtStatus.Open, DebtStatus.PartiallyPaid };
        var debts = await _db.Debts
            .AsNoTracking()
            .Include(d => d.Debtor)
            .Include(d => d.Payments)
            .Include(d => d.Installments)
            .Include(d => d.Owner)
            .Where(d => openStatuses.Contains(d.Status))
            .ToListAsync(ct);

        var candidates = new List<DebtReminderCandidate>();
        foreach (var debt in debts)
        {
            var owner = debt.Owner;
            var localHour = UserClock.GetLocalHour(owner.TimeZone, utcNow);
            if (!ReminderClassifier.ShouldSendThisHour(owner.RemindersMuted, owner.ReminderHourLocal, localHour))
            {
                continue;
            }

            var localToday = UserClock.GetLocalDate(owner.TimeZone, utcNow);
            var effectiveDue = DebtSchedule.EffectiveDueOn(debt);
            var kind = ReminderClassifier.Classify(effectiveDue, localToday);
            if (kind is null)
            {
                continue;
            }

            candidates.Add(new DebtReminderCandidate(
                debt.Id,
                debt.OwnerTelegramUserId,
                owner.Language,
                owner.TimeZone,
                debt.Debtor.DisplayName,
                DebtBalanceCalculator.Remaining(debt),
                debt.Currency,
                effectiveDue,
                ResolveScheduleSource(debt),
                localToday,
                kind.Value));
        }

        return candidates;
    }

    public async Task<bool> TryLogReminderAsync(
        Guid debtId,
        ReminderKind kind,
        DateOnly reminderDate,
        CancellationToken ct = default)
    {
        var exists = await _db.ReminderLogs.AnyAsync(
            r => r.DebtId == debtId && r.Kind == kind && r.ReminderDate == reminderDate,
            ct);
        if (exists)
        {
            return false;
        }

        _db.ReminderLogs.Add(new ReminderLog
        {
            DebtId = debtId,
            Kind = kind,
            ReminderDate = reminderDate
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    public async Task<LendingTrustAdvice> GetLendingTrustAsync(
        long ownerTelegramUserId,
        string displayName,
        string? telegramUsername,
        DateOnly today,
        CancellationToken ct = default)
    {
        var debtor = await FindDebtorAsync(ownerTelegramUserId, displayName, telegramUsername, ct);
        if (debtor is null)
        {
            return LendingTrustEvaluator.Evaluate([], today);
        }

        var debts = await _db.Debts
            .AsNoTracking()
            .Include(d => d.Payments)
            .Where(d => d.OwnerTelegramUserId == ownerTelegramUserId && d.DebtorId == debtor.Id)
            .ToListAsync(ct);

        return LendingTrustEvaluator.Evaluate(debts, today);
    }

    private IQueryable<Debt> OpenDebtsQuery(long ownerTelegramUserId) =>
        DebtsWithDetailsQuery(ownerTelegramUserId)
            .Where(d => d.Status == DebtStatus.Open || d.Status == DebtStatus.PartiallyPaid);

    private IQueryable<Debt> DebtsWithDetailsQuery(long ownerTelegramUserId) =>
        _db.Debts
            .AsNoTracking()
            .Include(d => d.Debtor)
            .Include(d => d.Payments)
            .Include(d => d.Installments)
            .Where(d => d.OwnerTelegramUserId == ownerTelegramUserId);

    private async Task<Debt?> TrackedDebtWithDetailsAsync(
        long ownerTelegramUserId,
        Guid debtId,
        CancellationToken ct) =>
        await _db.Debts
            .Include(d => d.Debtor)
            .Include(d => d.Payments)
            .Include(d => d.Installments)
            .FirstOrDefaultAsync(d => d.Id == debtId && d.OwnerTelegramUserId == ownerTelegramUserId, ct);

    private async Task<DateOnly> GetOwnerLocalTodayAsync(long ownerTelegramUserId, CancellationToken ct)
    {
        var timeZone = await _db.Users.AsNoTracking()
            .Where(u => u.TelegramUserId == ownerTelegramUserId)
            .Select(u => u.TimeZone)
            .FirstOrDefaultAsync(ct);

        return UserClock.GetLocalDate(timeZone, DateTimeOffset.UtcNow);
    }

    private async Task<Debtor?> FindDebtorAsync(
        long ownerTelegramUserId,
        string displayName,
        string? telegramUsername,
        CancellationToken ct)
    {
        Debtor? debtor = null;
        if (!string.IsNullOrWhiteSpace(telegramUsername))
        {
            var username = telegramUsername.Trim().TrimStart('@');
            debtor = await _db.Debtors.FirstOrDefaultAsync(
                d => d.OwnerTelegramUserId == ownerTelegramUserId && d.TelegramUsername == username,
                ct);
        }

        if (debtor is null)
        {
            debtor = await _db.Debtors.FirstOrDefaultAsync(
                d => d.OwnerTelegramUserId == ownerTelegramUserId
                     && d.TelegramUsername == null
                     && d.DisplayName == displayName.Trim(),
                ct);
        }

        return debtor;
    }

    private static DebtScheduleSource ResolveScheduleSource(Debt debt)
    {
        if (debt.Installments.Count > 0)
        {
            return DebtScheduleSource.Installment;
        }

        return debt.PromisedOn is not null ? DebtScheduleSource.Promised : DebtScheduleSource.Contractual;
    }

    private static DebtSummary ToSummary(Debt debt, DateOnly today)
    {
        var payments = debt.Payments
            .OrderBy(p => p.PaidAt)
            .Select(p => new PaymentLine(p.Id, p.Amount, p.PaidAt, p.Method, p.Note))
            .ToList();

        var totalPaid = DebtBalanceCalculator.TotalPaid(debt);
        var allocation = InstallmentAllocator.Allocate(debt.Installments, totalPaid);
        var installmentLines = allocation.Items
            .Select(i => new InstallmentLine(i.Sequence, i.Amount, i.DueOn, i.Status, i.Allocated))
            .ToList();

        var effectiveDue = DebtSchedule.EffectiveDueOn(debt);
        var scheduleSource = ResolveScheduleSource(debt);

        return new(
            debt.Id,
            debt.Debtor.DisplayName,
            debt.Debtor.TelegramUsername,
            debt.Principal,
            DebtBalanceCalculator.TotalOwed(debt),
            DebtBalanceCalculator.Remaining(debt),
            debt.Currency,
            debt.BorrowedOn,
            debt.DueOn,
            debt.PromisedOn,
            effectiveDue,
            scheduleSource,
            debt.Installments.Count > 0,
            allocation.NextUnpaid?.DueOn,
            allocation.NextUnpaid?.Amount,
            debt.Status,
            debt.InterestType,
            debt.InterestRate,
            debt.FeeAmount,
            debt.Notes,
            DebtHealthEvaluator.Evaluate(debt, today),
            payments,
            installmentLines);
    }
}
