namespace DebtorsBot.Domain.Entities;

public class Debtor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long OwnerTelegramUserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? TelegramUsername { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User Owner { get; set; } = null!;
    public ICollection<Debt> Debts { get; set; } = new List<Debt>();
}
