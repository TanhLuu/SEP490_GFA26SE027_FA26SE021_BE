using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed class TenantSubscriptionsActions(ISubscriptionReadStore reads, ISubscriptionDetailStore details, ISubscriptionWriteStore writes, ISubscriptionSessionStore sessions, ISubscriptionInvoiceCancellation? cancellation = null, ITenantLiveUsageReader? liveUsage = null)
{
    public async Task<HashSet<Guid>> GetImmediateChangeInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => SubscriptionImmediateChangeRules.Instructions(await details.InstructionsAsync(ids, ct));
    public Task<SubscriptionResponse> CancelSubscriptionPurchaseAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, bool overdueOnly, CancellationToken ct) => CancelCoreAsync(tenantId, subscriptionId, reason, now, overdueOnly, ct);
    private async Task<SubscriptionResponse> CancelCoreAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, bool overdueOnly, CancellationToken ct)
    {
        try
        {
            return await sessions.InTransactionAsync(async () =>
            {
                var tenant = RequiredTenant(await writes.LockTenantAsync(tenantId, ct));
                if (tenant.Status == TenantStatus.SUSPENDED)
                    throw new ConflictException("Subscription changes are unavailable while the Tenant is suspended.");
                var term = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId) ?? throw new NotFoundException("Subscription was not found in this Tenant.");
                // Recheck after locking: a sweep must not cancel a term whose payment just activated it.
                if (overdueOnly)
                {
                    var originalRequest = await details.InvoiceRequestAsync(subscriptionId, ct) ?? throw new ConflictException("The original subscription invoice request is missing.");
                    var originalSource = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(originalRequest.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new ConflictException("The original subscription invoice request is invalid.");
                    if (!SubscriptionPaymentDeadline.CanCancel(term, now, SubscriptionPaymentDeadline.DueAt(originalSource)))
                        return Map(term, now);
                }

                if (term.Status is not (TenantSubscriptionStatus.PENDING_PAYMENT or TenantSubscriptionStatus.CANCELLED) || term.BillingInvoiceId is not null)
                    throw new ConflictException("Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. Gói đã thanh toán tiếp tục theo thời hạn đã mua.");
                if (term.Operation == SubscriptionOperation.INITIAL && tenant.Status != TenantStatus.PENDING)
                    throw new ConflictException("Chỉ hủy gói đầu khi hiệp hội còn chờ kích hoạt và chưa thanh toán.");
                term.CancelUnpaidPurchase(now);
                var message = await details.InvoiceRequestAsync(subscriptionId, ct) ?? throw new ConflictException("The original subscription invoice request is missing.");
                var source = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(message.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                if (source is null || source.SubscriptionId != subscriptionId || source.TenantId != tenantId || source.EventId != message.EventId || source.PlanVersionId != term.PlanVersionId || message.PayloadVersion != 1)
                    throw new ConflictException("The subscription invoice request does not match its source.");
                if (cancellation is null)
                    throw new ServiceUnavailableException("Subscription billing cancellation is unavailable.");
                // Close provider links and void Billing before CANCELLED is committed in Platform.
                // Timeouts roll back Platform; retry safely repeats the same invoice cancellation.
                await cancellation.CancelAsync(source, reason, ct);
                if (term.Operation == SubscriptionOperation.INITIAL)
                {
                    var registration = await details.RegistrationAsync(tenantId, ct);
                    if (registration.RequestedPlanVersionId == term.PlanVersionId && !tenant.Subscriptions.Any(s => s.SubscriptionId != term.SubscriptionId && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED))
                        registration.ClearInitialPlan(term.PlanVersionId, now);
                }

                await writes.SaveAsync(ct);
                return Map(term, now);
            }, ct, "Subscription cancellation changed concurrently.");
        }
        catch (DomainValidationException e)
        {
            throw new ConflictException(e.Message, e);
        }
    }

    public Task<SubscriptionChangeResponse> PurchaseSubscriptionAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken ct, bool activateImmediately, Guid? expectedSubscriptionId = null) => sessions.InTransactionAsync<SubscriptionChangeResponse>(async () =>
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
        var next = TenantSubscriptionRules.CreateNext(tenantId, target.PlanVersionId, target.BillingPeriod, activateImmediately ? now : current.EndsAt > now ? current.EndsAt : now, now, operation);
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
