using DebtorsBot.Domain.Entities;
using DebtorsBot.Domain.Enums;

namespace DebtorsBot.Domain.Services;

public sealed record InstallmentAllocation(
    Guid InstallmentId,
    int Sequence,
    decimal Amount,
    DateOnly DueOn,
    decimal Allocated,
    InstallmentProgressStatus Status);

public sealed record InstallmentAllocationResult(
    IReadOnlyList<InstallmentAllocation> Items,
    InstallmentAllocation? NextUnpaid);

public static class InstallmentAllocator
{
    public static InstallmentAllocationResult Allocate(
        IEnumerable<DebtInstallment> installments,
        decimal totalPaid)
    {
        var ordered = installments
            .OrderBy(i => i.Sequence)
            .ToList();

        var remainingPaid = totalPaid < 0 ? 0m : totalPaid;
        var items = new List<InstallmentAllocation>(ordered.Count);
        InstallmentAllocation? nextUnpaid = null;

        foreach (var installment in ordered)
        {
            var allocated = remainingPaid >= installment.Amount
                ? installment.Amount
                : remainingPaid;
            remainingPaid -= allocated;

            var status = allocated <= 0
                ? InstallmentProgressStatus.Unpaid
                : allocated >= installment.Amount
                    ? InstallmentProgressStatus.Covered
                    : InstallmentProgressStatus.Partial;

            var row = new InstallmentAllocation(
                installment.Id,
                installment.Sequence,
                installment.Amount,
                installment.DueOn,
                allocated,
                status);
            items.Add(row);

            if (nextUnpaid is null && status != InstallmentProgressStatus.Covered)
            {
                nextUnpaid = row;
            }
        }

        return new InstallmentAllocationResult(items, nextUnpaid);
    }
}
