using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
public sealed class RecordEventFeeRefundCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventFeeRefunds refunds, ICommunityAccessAuthorizer authorizer, ICurrentActor actor, IOutboxStore outbox, ICommunityUnitOfWork unit, TimeProvider clock) : IRequestHandler<RecordEventFeeRefundCommand, EventFeePayment>
{
    public async Task<EventFeePayment> Handle(RecordEventFeeRefundCommand command, CancellationToken ct)
    {
        var account = EventFeeRefundRules.RequireAdmin(authorizer, actor, command.TenantId);
        // The bank reference lets the company check the transfer against its own statement.
        if (string.IsNullOrWhiteSpace(command.Request?.Note))
            throw new InputValidationException("EVENT_FEE_REFUND_REFERENCE_REQUIRED", "note");
        var (e, registration) = await EventFeeRefundRules.PaidRegistrationAsync(events, registrations, command.TenantId, command.EventId, command.RegistrationId, ct);
        var payment = await refunds.RecordAsync(command.TenantId, registration.RegistrationId, account, command.Request, ct);
        outbox.Append(CommunityLifecycleMessages.RefundStatement(e, registration, EventFeeRefundRules.RecordedNotice(payment), clock.GetUtcNow()));
        await unit.SaveChangesAsync(ct);
        return payment;
    }
}
