using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Cancel;
public sealed class CancelCommandHandler(IInitialPaymentStore store, ICurrentAccount actor, ISender mediator, TimeProvider clock) : IRequestHandler<CancelCommand, bool>
{
    public async Task<bool> Handle(CancelCommand r, CancellationToken ct)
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
        await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelSubscriptionPurchase.CancelSubscriptionPurchaseCommand(term.TenantId, term.SubscriptionId, BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionCancellationReasons.InitialPurchaseCancelled, clock.GetUtcNow()), ct);
        return true;
    }
}
