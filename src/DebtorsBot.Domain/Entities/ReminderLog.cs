using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Entities;

public class ReminderLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DebtId { get; set; }
    public ReminderKind Kind { get; set; }
    public DateOnly ReminderDate { get; set; }
    public DateTimeOffset SentAt { get; set; } = DateTimeOffset.UtcNow;

    public Debt Debt { get; set; } = null!;
}
