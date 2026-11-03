using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationBillingOverview;
public sealed record MonthlyCollection(int Year, int Month, decimal Amount);
public sealed record AssociationBillingOverview(int InvoiceCount, int PaidCount, int OverdueCount, decimal CollectedAmount, DateTimeOffset EvaluatedAt, IReadOnlyList<MonthlyCollection> Months);
public interface IAssociationBillingOverviewStore
{
    Task<AssociationBillingTotals?> TotalsAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct);
    Task<MonthlyCollection[]> CollectionsAsync(Guid tenantId, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
}

public sealed record AssociationBillingTotals(int Count, int Paid, int Overdue, decimal Collected);
