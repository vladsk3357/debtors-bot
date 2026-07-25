using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Entities;

public class User
{
    public long TelegramUserId { get; set; }
    public string? Language { get; set; }
    public string TimeZone { get; set; } = "UTC";
    public CurrencyCode DefaultCurrency { get; set; } = CurrencyCode.UAH;
    public InterestType DefaultInterestType { get; set; } = InterestType.None;
    public decimal DefaultInterestRate { get; set; }
    public decimal DefaultFeeAmount { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Debtor> Debtors { get; set; } = new List<Debtor>();
    public ICollection<Debt> Debts { get; set; } = new List<Debt>();
}
