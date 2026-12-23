using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationBillingOverview.Queries.GetOverview;
public sealed class AssociationBillingOverviewQueryHandler(IBillingActor actor, IAssociationBillingOverviewStore store, TimeProvider clock) : IRequestHandler<AssociationBillingOverviewQuery, AssociationBillingOverview>
{
    public async Task<AssociationBillingOverview> Handle(AssociationBillingOverviewQuery request, CancellationToken ct)
    {
        actor.AssociationInvoices(request.TenantId, "TENANT_ADMINISTRATION_FORBIDDEN");
        var now = clock.GetUtcNow();
        var totals = await store.TotalsAsync(request.TenantId, now, ct);
        var local = now.ToOffset(TimeSpan.FromHours(7));
        var first = new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, TimeSpan.FromHours(7)).AddMonths(-5);
        var payments = await store.CollectionsAsync(request.TenantId, now, first.ToUniversalTime(), first.AddMonths(6).ToUniversalTime(), ct);
        var months = Enumerable.Range(0, 6).Select(offset =>
        {
            var month = first.AddMonths(offset);
            return payments.SingleOrDefault(p => p.Year == month.Year && p.Month == month.Month) ?? new MonthlyCollection(month.Year, month.Month, 0);
        }).ToArray();
        return new(totals?.Count ?? 0, totals?.Paid ?? 0, totals?.Overdue ?? 0, totals?.Collected ?? 0, now, months, await store.RecordedRefundsAsync(request.TenantId, ct));
    }
}
