using MediatR;
using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CancelInitialPayment;
public sealed class CancelInitialPaymentCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, TimeProvider clock, TenantSubscriptionsActions tenantSubscriptionsActions) : IRequestHandler<CancelInitialPaymentCommand, bool>
{
    public async Task<bool> Handle(CancelInitialPaymentCommand r, CancellationToken ct)
    {
        var registrationId = r.RegistrationId;
        var subscriptionId = r.SubscriptionId;
        if (subscriptionId == Guid.Empty)
            throw new ApplicationValidationException("Mã khoản mua không hợp lệ.");
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new ForbiddenException("Authentication is required.");
        var registration = await store.RegistrationAsync(registrationId, actor.AccountId.Value, ct) ?? throw new NotFoundException("Registration was not found.");
        var term = await store.InitialAsync(registration.ApprovedTenantId ?? Guid.Empty, subscriptionId, ct) ?? throw new ConflictException("Không có kỳ gói đầu đang chờ thanh toán.");
        if (term.Status == TenantSubscriptionStatus.CANCELLED)
            return true;
        if (term.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
            throw new ConflictException("Kỳ gói đầu không còn chờ thanh toán.");
        await tenantSubscriptionsActions.CancelSubscriptionPurchaseAsync(term.TenantId, term.SubscriptionId, SubscriptionCancellationReasons.InitialPurchaseCancelled, clock.GetUtcNow(), false, ct);
        return true;
    }
}
