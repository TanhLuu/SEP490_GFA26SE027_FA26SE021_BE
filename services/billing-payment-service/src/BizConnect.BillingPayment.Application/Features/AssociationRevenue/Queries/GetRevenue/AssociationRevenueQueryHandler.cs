using BizConnect.BillingPayment.Application.Common;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.AssociationRevenue.Queries.GetRevenue;
public sealed class AssociationRevenueQueryHandler(IBillingActor actor, IAssociationRevenueStore store, TimeProvider clock, BizConnect.Caching.IReadCache? cache = null) : IRequestHandler<AssociationRevenueQuery, AssociationRevenueReport>
{
    public async Task<AssociationRevenueReport> Handle(AssociationRevenueQuery request, CancellationToken ct)
    {
        var user = actor.Identity;
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(user!.RoleKind == "SYSTEM" && user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null, 403, "REVENUE_REPORT_FORBIDDEN");
        BillingActor.Require(request.Page is> 0 and <= 100000 && request.PageSize is> 0 and <= 100 && request.TenantId != Guid.Empty, 400, "INVALID_REVENUE_QUERY");
        BillingActor.Require(request.FromDate.HasValue == request.ToDate.HasValue, 400, "INVALID_REVENUE_PERIOD");
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var from = request.FromDate ?? new DateOnly(today.Year, today.Month, 1);
        var to = request.ToDate ?? today;
        var(start, end) = RevenuePeriod.Range(from, to);
        async Task<AssociationRevenueReport> Source(CancellationToken token)
        {
            var result = await store.ReadAsync(start, end, request.TenantId, request.Page, request.PageSize, token);
            return new(from, to, result.Totals, result.Associations);
        }

        return cache is null ? await Source(ct) : await cache.ReadAsync(request.TenantId?.ToString("N") ?? "platform", "revenue-reports", new { from, to, request.TenantId, request.Page, request.PageSize }, 15, Source, ct);
    }
}
