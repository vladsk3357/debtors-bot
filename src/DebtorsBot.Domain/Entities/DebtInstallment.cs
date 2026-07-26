namespace DebtorsBot.Domain.Entities;

public class DebtInstallment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DebtId { get; set; }
    public int Sequence { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueOn { get; set; }

    public Debt Debt { get; set; } = null!;
}
