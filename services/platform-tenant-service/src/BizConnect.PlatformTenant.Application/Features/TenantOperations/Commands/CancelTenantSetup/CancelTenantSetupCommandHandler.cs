using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.CancelTenantSetup;
public sealed class CancelTenantSetupCommandHandler(ITenantOperationsReader reader, ITenantOperationsWriter writer, ICurrentAccount currentAccount, TimeProvider timeProvider, TenantSubscriptions.TenantSubscriptionsActions subscriptions) : TenantOperationsContext(reader, writer, currentAccount, timeProvider), IRequestHandler<CancelTenantSetupCommand, TenantLifecycleResponse>
{
    public async Task<TenantLifecycleResponse> Handle(CancelTenantSetupCommand message, CancellationToken ct)
    {
        var current = await reader.TenantAsync(message.TenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        RequireVersion(current, message.Request);
        if (current.Status != TenantStatus.PENDING)
            throw new ConflictException("Chỉ hủy khởi tạo khi hiệp hội còn chờ kích hoạt.", "TENANT_SETUP_NOT_PENDING");
        // Checked before anything is cancelled at Billing: a refused reason must leave the package as it is.
        TenantRules.SuspensionReason(message.Request.Reason);
        // The first package is cancelled on its own first: Billing closes the payment link and refuses once money has
        // arrived, in which case the setup goes on. A failure after this step is safe to retry.
        foreach (var term in (await reader.SubscriptionsAsync(message.TenantId, ct)).Where(x => x.Status == TenantSubscriptionStatus.PENDING_PAYMENT))
            await subscriptions.CancelSubscriptionPurchaseAsync(message.TenantId, term.SubscriptionId, TenantSubscriptions.SubscriptionCancellationReasons.SetupCancelled, Now, false, ct);
        return await ChangeAsync(message.TenantId, message.Request, async tenant =>
        {
            if (tenant.Subscriptions.Any(x => x.Status != TenantSubscriptionStatus.CANCELLED))
                throw new ConflictException("Hiệp hội vừa chọn hoặc thanh toán gói. Tải lại trước khi thử lại.", "CONCURRENCY_CONFLICT");
            tenant.CancelSetup(ActorId, message.Request.Reason, Now);
            if (await reader.OpenDossierAsync(message.TenantId, ct) is { } dossier)
            {
                writer.AddDossierHistory(new AssociationVerificationHistory
                {
                    HistoryId = Guid.NewGuid(), VerificationId = dossier.VerificationId, FromStatus = dossier.Status,
                    ToStatus = AssociationVerificationStatus.CANCELLED, Reason = message.Request.Reason.Trim(), ChangedByAccountId = ActorId, ChangedAt = Now
                });
                dossier.Status = AssociationVerificationStatus.CANCELLED;
                dossier.DecisionReason = message.Request.Reason.Trim();
                dossier.DecidedAt = dossier.UpdatedAt = Now;
                dossier.DecidedByAccountId = ActorId;
                dossier.Version++;
            }

            await AccessAsync(tenant, IntegrationEventTypes.AssociationAdminAccountReleaseRequested, ct);
        }, ct);
    }
}
