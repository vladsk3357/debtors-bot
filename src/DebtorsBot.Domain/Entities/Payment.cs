using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DebtId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset PaidAt { get; set; } = DateTimeOffset.UtcNow;
    public PaymentMethod Method { get; set; }
    public string? Note { get; set; }

    public Debt Debt { get; set; } = null!;
}
