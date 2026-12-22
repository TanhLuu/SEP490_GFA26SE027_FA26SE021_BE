using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RevokeEventFeeRefund;
public sealed class RevokeEventFeeRefundCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventFeeRefunds refunds, ICommunityAccessAuthorizer authorizer, ICurrentActor actor, IOutboxStore outbox, ICommunityUnitOfWork unit, TimeProvider clock) : IRequestHandler<RevokeEventFeeRefundCommand, EventFeePayment>
{
    public async Task<EventFeePayment> Handle(RevokeEventFeeRefundCommand command, CancellationToken ct)
    {
        var account = EventFeeRefundRules.RequireAdmin(authorizer, actor, command.TenantId);
        var refundId = command.Request?.EventFeeRefundId ?? Guid.Empty;
        if (refundId == Guid.Empty)
            throw new InputValidationException("INVALID_EVENT_FEE_REFUND_ID", "eventFeeRefundId");
        var reason = command.Request?.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 500)
            throw new InputValidationException("EVENT_FEE_REFUND_REASON_REQUIRED", "reason");
        var (e, registration) = await EventFeeRefundRules.PaidRegistrationAsync(events, registrations, command.TenantId, command.EventId, command.RegistrationId, ct);
        var payment = await refunds.RevokeAsync(command.TenantId, registration.RegistrationId, account, refundId, reason, ct);
        // The company is told of every withdrawal and its reason; it also stays in the invoice history.
        outbox.Append(CommunityLifecycleMessages.RefundStatement(e, registration, EventFeeRefundRules.RevokedNotice(reason, clock.GetUtcNow()), clock.GetUtcNow()));
        await unit.SaveChangesAsync(ct);
        return payment;
    }
}
