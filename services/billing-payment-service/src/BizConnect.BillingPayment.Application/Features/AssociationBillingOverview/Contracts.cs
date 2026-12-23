using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationBillingOverview;
public sealed record MonthlyCollection(int Year, int Month, decimal Amount);
public sealed record AssociationBillingOverview(int InvoiceCount, int PaidCount, int OverdueCount, decimal CollectedAmount, DateTimeOffset EvaluatedAt, IReadOnlyList<MonthlyCollection> Months, decimal RecordedRefundAmount = 0);
public interface IAssociationBillingOverviewStore
{
    Task<AssociationBillingTotals?> TotalsAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct);
    /// <summary>Event fees the association recorded as paid back outside BizConnect.</summary>
    Task<decimal> RecordedRefundsAsync(Guid tenantId, CancellationToken ct);
    Task<MonthlyCollection[]> CollectionsAsync(Guid tenantId, DateTimeOffset now, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
}

public sealed record AssociationBillingTotals(int Count, int Paid, int Overdue, decimal Collected);
