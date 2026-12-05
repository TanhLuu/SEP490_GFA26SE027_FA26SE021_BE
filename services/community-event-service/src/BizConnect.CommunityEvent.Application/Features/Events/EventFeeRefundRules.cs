using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events;

/// <summary>
/// Only the Association Admin records that a collected fee of a cancelled paid event was paid back outside
/// BizConnect: money matters stay with the AA, staff only read the registrations.
/// </summary>
public static class EventFeeRefundRules
{
    public static Guid RequireAdmin(ICommunityAccessAuthorizer authorizer, ICurrentActor actor, Guid tenant)
    {
        EventAccessRules.Manage(authorizer, tenant);
        if (actor.Role != "ASSOCIATION_ADMIN" || actor.AccountId is not { } account)
            throw new ForbiddenException("EVENT_FEE_REFUND_ADMIN_ONLY");
        return account;
    }

    public static async Task<EventRegistration> PaidRegistrationAsync(IEventStore events, IEventRegistrationStore registrations, Guid tenant, Guid eventId, Guid registrationId, CancellationToken ct)
    {
        var e = await events.FindAsync(tenant, eventId, ct) ?? throw new NotFoundException();
        if (e.Status != EventStatus.CANCELLED || !e.PaymentRequired)
            throw new EventFeeRefundException(409, "EVENT_NOT_CANCELLED_PAID_EVENT");
        var registration = await registrations.RegistrationByIdAsync(eventId, registrationId, ct);
        if (registration?.BillingInvoiceId is null)
            throw new NotFoundException();
        return registration;
    }
}
