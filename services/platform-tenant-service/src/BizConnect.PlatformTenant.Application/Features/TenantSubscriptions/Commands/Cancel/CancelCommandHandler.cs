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
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelSubscriptionPurchase;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Cancel;
public sealed class CancelCommandHandler(ISubscriptionDetailStore details, ISubscriptionWriteStore writes, ISubscriptionSessionStore sessions, ITenantAccessAuthorizer authorizer, TimeProvider clock, ISubscriptionInvoiceCancellation? cancellation = null) : IRequestHandler<CancelCommand, SubscriptionResponse>, IRequestHandler<CancelSubscriptionPurchaseCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(CancelCommand r, CancellationToken ct)
    {
        authorizer.EnsureTenantAccess(r.TenantId, TenantPermissions.SubscriptionManage);
        return CancelCoreAsync(r.TenantId, r.SubscriptionId, SubscriptionCancellationReasons.RequestedByAssociation, clock.GetUtcNow(), false, ct);
    }

    public Task<SubscriptionResponse> Handle(CancelSubscriptionPurchaseCommand r, CancellationToken ct) => CancelCoreAsync(r.TenantId, r.SubscriptionId, r.Reason, r.Now, r.OverdueOnly, ct);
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
                    var originalSource = System.Text.Json.JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(originalRequest.Payload, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? throw new ConflictException("The original subscription invoice request is invalid.");
                    if (!SubscriptionPaymentDeadline.CanCancel(term, now, SubscriptionPaymentDeadline.DueAt(originalSource)))
                        return Map(term, now);
                }

                if (term.Status is not (TenantSubscriptionStatus.PENDING_PAYMENT or TenantSubscriptionStatus.CANCELLED) || term.BillingInvoiceId is not null)
                    throw new ConflictException("Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán. Gói đã thanh toán tiếp tục theo thời hạn đã mua.");
                if (term.Operation == SubscriptionOperation.INITIAL && tenant.Status != TenantStatus.PENDING)
                    throw new ConflictException("Chỉ hủy gói đầu khi hiệp hội còn chờ kích hoạt và chưa thanh toán.");
                term.CancelUnpaidPurchase(now);
                var message = await details.InvoiceRequestAsync(subscriptionId, ct) ?? throw new ConflictException("The original subscription invoice request is missing.");
                var source = System.Text.Json.JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(message.Payload, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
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
}
