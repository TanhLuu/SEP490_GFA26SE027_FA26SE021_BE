using MediatR;

using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;
public sealed class ActivateTenantSubscriptionNowCommandHandler(ISubscriptionWriteStore writes, ISubscriptionSessionStore sessions, ITenantAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<ActivateTenantSubscriptionNowCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(ActivateTenantSubscriptionNowCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (!r.Request.AcceptRemainingTimeLoss)
            throw new ApplicationValidationException("Cần xác nhận mất thời gian còn lại của gói cũ trước khi kích hoạt ngay.");
        var tenantId = r.TenantId;
        var subscriptionId = r.SubscriptionId;
        var now = clock.GetUtcNow();
        return sessions.InTransactionAsync(async () =>
        {
            var tenant = RequiredTenant(await writes.LockTenantAsync(tenantId, ct));
            var next = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId) ?? throw new NotFoundException("Không tìm thấy kỳ đăng ký của hiệp hội.");
            SubscriptionImmediateChangeRules.Apply(tenant, next, now, allowPaidRenewal: true);
            await writes.SaveAsync(ct);
            return Map(next, now);
        }, ct, "Kỳ đăng ký đã thay đổi đồng thời. Vui lòng tải lại.");
    }
}
