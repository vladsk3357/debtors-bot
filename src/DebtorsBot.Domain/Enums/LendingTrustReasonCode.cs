namespace DebtorsBot.Domain.Enums;

public enum LendingTrustReasonCode
{
    NoHistory = 0,
    HasOverdueOpen = 1,
    HasOpenDebts = 2,
    LateRepayments = 3,
    StrongOnTimeHistory = 4
}
