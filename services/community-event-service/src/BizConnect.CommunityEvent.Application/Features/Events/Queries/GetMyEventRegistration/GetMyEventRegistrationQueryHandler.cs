using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetMyEventRegistration;
public sealed class GetMyEventRegistrationQueryHandler(ISender sender, IEventStore repository, IEventRegistrationStore registrationStore) : IRequestHandler<GetMyEventRegistrationQuery, EventRegistrationDto>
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
        return EventRegistrationDto.From(r);
    }
}
