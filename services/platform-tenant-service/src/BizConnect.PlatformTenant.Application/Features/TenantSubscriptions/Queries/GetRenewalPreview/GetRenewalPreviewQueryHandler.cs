using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetRenewalPreview;
public sealed class GetRenewalPreviewQueryHandler(ISubscriptionReadStore reads, ISubscriptionSessionStore sessions, ITenantAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetRenewalPreviewQuery, SubscriptionRenewalPreviewResponse>
{
    public Task<SubscriptionRenewalPreviewResponse> Handle(GetRenewalPreviewQuery r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        var tenantId = r.TenantId;
        var now = clock.GetUtcNow();
        return sessions.InTransactionAsync(async () =>
        {
            var tenant = await reads.TenantAsync(tenantId, ct) ?? throw new NotFoundException("Không tìm thấy hiệp hội.");
            EnsureCanPurchase(tenant);
            var current = RenewalReference(tenant, now);
            var target = RequiredRenewalTarget(await reads.RenewalTargetAsync(current.PlanVersion.PlanId, now, ct));
            var original = await reads.VersionDetailsAsync(current.PlanVersionId, ct);
            var startsAt = current.EndsAt > now ? current.EndsAt : now;
            var previous = MapRenewalVersion(original);
            var renewal = MapRenewalVersion(target);
            var benefitsChanged = !previous.Features.Select(f => f.Code).SequenceEqual(renewal.Features.Select(f => f.Code)) || !previous.Quotas.Select(q => (q.Code, q.LimitValue)).SequenceEqual(renewal.Quotas.Select(q => (q.Code, q.LimitValue))) || !(original.AiModels ?? []).OrderBy(m => m.ProviderCode).ThenBy(m => m.ModelCode).SequenceEqual((target.AiModels ?? []).OrderBy(m => m.ProviderCode).ThenBy(m => m.ModelCode));
            var result = new SubscriptionRenewalPreviewResponse(current.SubscriptionId, target.Plan.Name, previous, renewal, startsAt, TenantSubscription.CalculateEndsAt(startsAt, target.BillingPeriod), original.PriceAmount != target.PriceAmount, benefitsChanged);
            return result;
        }, ct, isolation: System.Data.IsolationLevel.RepeatableRead);
    }
}
