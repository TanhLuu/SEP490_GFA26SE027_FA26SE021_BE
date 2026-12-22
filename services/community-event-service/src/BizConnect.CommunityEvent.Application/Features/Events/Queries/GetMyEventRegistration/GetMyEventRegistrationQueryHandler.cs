using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetMyEventRegistration;
public sealed class GetMyEventRegistrationQueryHandler(ISender sender, IEventStore repository, IEventRegistrationStore registrationStore, IEventFeeRefunds refunds, InactiveAssociationAccess? inactive = null) : IRequestHandler<GetMyEventRegistrationQuery, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(GetMyEventRegistrationQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        if (await repository.FindAsync(tenant, id, ct)is null)
            throw new NotFoundException();
        var r = await registrationStore.RegistrationAsync(id, context.AccountId, ct) ?? throw new NotFoundException();
        if (r.CompanyId != context.CompanyId)
            throw new NotFoundException();
        var mine = EventRegistrationDto.From(r);
        if (inactive is not { OwnRegistrationOnly: true } || r.BillingInvoiceId is null)
            return mine;
        // The rest of the association is out of reach now, so what was paid and paid back comes with the registration.
        var payment = (await refunds.PaymentsAsync(tenant, [r.RegistrationId], ct)).SingleOrDefault(p => p.RegistrationId == r.RegistrationId);
        return mine with { Payment = payment is { Refund: { } refund } ? payment with { Refund = refund with { ConfirmedBy = Guid.Empty } } : payment };
    }
}
