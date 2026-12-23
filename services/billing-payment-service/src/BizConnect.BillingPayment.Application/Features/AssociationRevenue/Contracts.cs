using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationRevenue;
public sealed record RevenueTotals(decimal MembershipRevenue, decimal EventRevenue, int InvoiceCount, decimal RecordedRefunds = 0)
{
    public decimal TotalRevenue => MembershipRevenue + EventRevenue;
    /// <summary>What the association keeps: collected minus the event fees it recorded as paid back outside BizConnect.</summary>
    public decimal RevenueAfterRefunds => TotalRevenue - RecordedRefunds;
}

public sealed record AssociationRevenueRow(Guid TenantId, decimal MembershipRevenue, decimal EventRevenue, int InvoiceCount, DateTimeOffset? LastPaidAt, decimal RecordedRefunds = 0)
{
    public decimal TotalRevenue => MembershipRevenue + EventRevenue;
    /// <summary>What the association keeps: collected minus the event fees it recorded as paid back outside BizConnect.</summary>
    public decimal RevenueAfterRefunds => TotalRevenue - RecordedRefunds;
}

public sealed record AssociationRevenueReport(DateOnly FromDate, DateOnly ToDate, RevenueTotals Totals, Page<AssociationRevenueRow> Associations);
public interface IAssociationRevenueStore
{
    Task<(RevenueTotals Totals, Page<AssociationRevenueRow> Associations)> ReadAsync(DateTimeOffset start, DateTimeOffset end, Guid? tenant, int page, int pageSize, CancellationToken ct);
}

public static class RevenuePeriod
{
    public static (DateTimeOffset Start, DateTimeOffset End) Range(DateOnly from, DateOnly to)
    {
        BillingActor.Require(from > DateOnly.MinValue && from <= to && to < DateOnly.MaxValue, 400, "INVALID_REVENUE_PERIOD");
        // A business date is a Vietnam calendar day, not the browser or database session timezone.
        return (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime(), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime());
    }
}
