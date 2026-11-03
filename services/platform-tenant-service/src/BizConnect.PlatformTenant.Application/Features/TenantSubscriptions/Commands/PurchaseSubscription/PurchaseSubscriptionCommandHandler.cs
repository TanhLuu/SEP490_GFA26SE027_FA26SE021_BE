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
using ChangePlanCommand = BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangePlan.ChangePlanCommand;
using RenewCommand = BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Renew.RenewCommand;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.PurchaseSubscription;
public sealed class PurchaseSubscriptionCommandHandler(ISubscriptionReadStore reads, ISubscriptionDetailStore details, ISubscriptionWriteStore writes, ISubscriptionSessionStore sessions, ITenantAccessAuthorizer authorizer, TimeProvider clock, ITenantLiveUsageReader? liveUsage = null) : IRequestHandler<ChangePlanCommand, SubscriptionChangeResponse>, IRequestHandler<RenewCommand, SubscriptionChangeResponse>
{
    public Task<SubscriptionChangeResponse> Handle(ChangePlanCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (r.TargetPlanVersionId == Guid.Empty)
            throw new ApplicationValidationException("TargetPlanVersionId is required.");
        if (r.Operation == SubscriptionOperation.CHANGE_PLAN && !r.AcceptRemainingTimeLoss)
            throw new ApplicationValidationException("Cần xác nhận mất thời gian còn lại của gói cũ trước khi đổi gói ngay.");
        return CreateNextCoreAsync(r.TenantId, r.TargetPlanVersionId, r.Operation, clock.GetUtcNow(), ct, r.Operation == SubscriptionOperation.CHANGE_PLAN);
    }

    public Task<SubscriptionChangeResponse> Handle(RenewCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        if (r.Request.ExpectedPlanVersionId == Guid.Empty || r.Request.ExpectedSubscriptionId == Guid.Empty)
            throw new ApplicationValidationException("Vui lòng xem thông tin gia hạn trước khi xác nhận.");
        return CreateNextCoreAsync(r.TenantId, r.Request.ExpectedPlanVersionId, SubscriptionOperation.RENEW, clock.GetUtcNow(), ct, false, r.Request.ExpectedSubscriptionId);
    }

    private Task<SubscriptionChangeResponse> CreateNextCoreAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken ct, bool activateImmediately, Guid? expectedSubscriptionId = null) => sessions.InTransactionAsync<SubscriptionChangeResponse>(async () =>
    {
        var tenant = RequiredTenant(await writes.LockTenantAsync(tenantId, ct));
        EnsureCanPurchase(tenant);
        var effective = CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now);
        var current = effective ?? (operation == SubscriptionOperation.RENEW ? RenewalReference(tenant, now) : null) ?? throw new ConflictException("A current or completed subscription is required for renewal.");
        PlanVersion target;
        if (operation == SubscriptionOperation.RENEW)
        {
            // Catalog publication/metadata changes use this same plan row lock. Re-evaluate after acquiring it.
            await writes.LockPlanAsync(current.PlanVersion.PlanId, ct);
            target = RequiredRenewalTarget(await reads.RenewalTargetAsync(current.PlanVersion.PlanId, now, ct));
            if (expectedSubscriptionId.HasValue && current.SubscriptionId != expectedSubscriptionId.Value || target.PlanVersionId != targetPlanVersionId)
                throw new ConflictException("Thông tin gói hoặc kỳ đăng ký đã thay đổi. Vui lòng xem lại thông tin gia hạn trước khi xác nhận.");
            target = await writes.TrackedVersionAsync(target.PlanVersionId, ct);
        }
        else
        {
            target = await writes.LockVersionAsync(targetPlanVersionId, ct) ?? throw new NotFoundException("Target PlanVersion was not found.");
        }

        if (target.Plan.Status != CatalogStatus.ACTIVE || target.EffectiveFrom > now || target.EffectiveTo <= now)
            throw new ConflictException("Target PlanVersion is not selectable at request time.");
        if (operation == SubscriptionOperation.CHANGE_PLAN && target.PlanVersionId == current.PlanVersionId)
            throw new ConflictException("Change-plan requires a different PlanVersion.");
        if (activateImmediately && operation != SubscriptionOperation.CHANGE_PLAN)
            throw new ConflictException("Chỉ đổi gói mới được kích hoạt ngay sau thanh toán.");
        var next = TenantSubscription.CreateNext(tenantId, target.PlanVersionId, target.BillingPeriod, activateImmediately ? now : current.EndsAt > now ? current.EndsAt : now, now, operation);
        writes.Add(next);
        writes.Add(SubscriptionInvoiceRequest.Create(next, target, now, activateImmediately));
        var warnings = await GetWarningsAsync(tenantId, target, ct);
        await writes.SaveAsync(ct);
        return new(Map(next, now, activateImmediately), warnings);
    }, ct, "Subscription creation conflicts with current data.");
    private async Task<IReadOnlyList<QuotaChangeWarning>> GetWarningsAsync(Guid tenantId, PlanVersion target, CancellationToken ct)
    {
        if (liveUsage is null)
            throw new InvalidOperationException("Live usage reader must be configured.");
        var company = await liveUsage.ReadAsync(tenantId, ct);
        var warnings = new List<QuotaChangeWarning>();
        foreach (var quota in target.Quotas)
        {
            var code = await details.QuotaCodeAsync(quota.QuotaId, ct);
            decimal? used = code == "ACTIVE_MEMBERS" ? company.ActiveMembers + company.ReservedMembers : null;
            if (code == "AI_ANALYSES_PER_MONTH")
                used = (await liveUsage.AnalysesAsync(tenantId, ct)).AnalysesUsed;
            if (used > quota.LimitValue)
                warnings.Add(new(quota.QuotaId, used.Value, quota.LimitValue, "USAGE_EXCEEDS_TARGET_QUOTA"));
        }

        return warnings;
    }
}
