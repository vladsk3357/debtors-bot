using DebtorsBot.Domain.Enums;
using DebtorsBot.Domain.Services;
using Xunit;

namespace DebtorsBot.Domain.Tests;

public class DebtBalanceCalculatorTests
{
    [Fact]
    public void FixedFee_IsAddedOnce()
    {
        var fee = DebtBalanceCalculator.CalculateInterestOrFee(InterestType.FixedFee, 1000m, 0m, 50m);
        Assert.Equal(50m, fee);
    }

    [Fact]
    public void Percent_IsAppliedToPrincipal()
    {
        var fee = DebtBalanceCalculator.CalculateInterestOrFee(InterestType.PercentOfPrincipal, 200m, 10m, 0m);
        Assert.Equal(20m, fee);
    }

    [Fact]
    public void None_ReturnsZero()
    {
        Assert.Equal(0m, DebtBalanceCalculator.CalculateInterestOrFee(InterestType.None, 100m, 5m, 5m));
    }
}
