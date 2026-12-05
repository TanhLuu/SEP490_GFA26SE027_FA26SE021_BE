using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
public sealed class RecordEventFeeRefundCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventFeeRefunds refunds, ICommunityAccessAuthorizer authorizer, ICurrentActor actor) : IRequestHandler<RecordEventFeeRefundCommand, EventFeePayment>
{
    public async Task<EventFeePayment> Handle(RecordEventFeeRefundCommand command, CancellationToken ct)
    {
        var account = EventFeeRefundRules.RequireAdmin(authorizer, actor, command.TenantId);
        var registration = await EventFeeRefundRules.PaidRegistrationAsync(events, registrations, command.TenantId, command.EventId, command.RegistrationId, ct);
        return await refunds.RecordAsync(command.TenantId, registration.RegistrationId, account, command.Request, ct);
    }
}
