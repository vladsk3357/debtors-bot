using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Entities;

public class Debt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long OwnerTelegramUserId { get; set; }
    public Guid DebtorId { get; set; }
    public decimal Principal { get; set; }
    public CurrencyCode Currency { get; set; }
    public DateOnly BorrowedOn { get; set; }
    public DateOnly DueOn { get; set; }
    public DateOnly? PromisedOn { get; set; }
    public DebtStatus Status { get; set; } = DebtStatus.Open;
    public InterestType InterestType { get; set; } = InterestType.None;
    public decimal InterestRate { get; set; }
    public decimal FeeAmount { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }

    public User Owner { get; set; } = null!;
    public Debtor Debtor { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<DebtInstallment> Installments { get; set; } = new List<DebtInstallment>();
    public ICollection<ReminderLog> ReminderLogs { get; set; } = new List<ReminderLog>();
}
