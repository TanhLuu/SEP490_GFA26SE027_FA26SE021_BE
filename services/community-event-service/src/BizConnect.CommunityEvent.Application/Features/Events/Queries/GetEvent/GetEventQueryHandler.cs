using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
public sealed class GetEventQueryHandler(ISender sender, IEventStore repository, ICommunityAccessAuthorizer authorizer, IEventRegistrationStore registrations, TimeProvider clock, InactiveAssociationAccess? inactive = null) : IRequestHandler<GetEventQuery, EventDto>
{
    public async Task<EventDto> Handle(GetEventQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        if (EventAccessRules.CanReadManagement(authorizer, tenant))
            return await DetailAsync(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException(), ct);
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        var e = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (e.Status == EventStatus.DRAFT)
            throw new NotFoundException();
        // The association does not operate: only a company with a registration of its own still sees the event, without the
        // joining link. It need not be a member any more, as it may still be waiting for its refund.
        if (inactive is { OwnRegistrationOnly: true })
            return (await registrations.RegistrationAsync(e.EventId, context.AccountId, ct))?.CompanyId == context.CompanyId
                ? await DetailAsync(e, ct) with { OnlineUrl = null, ReadOnly = true }
                : throw new ForbiddenException("TENANT_NOT_ACTIVE");
        EventAccessRules.EnsureEligible(e, context);
        var detail = await DetailAsync(e, ct);
        // The joining link is for attendees: a company sees it once its registration is confirmed.
        if (detail.OnlineUrl is null) return detail;
        if (e.Status is not (EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED) || clock.GetUtcNow() >= e.EndsAt)
            return detail with { OnlineUrl = null };
        if ((await registrations.RegistrationAsync(e.EventId, context.AccountId, ct))?.Status != EventRegistrationStatus.CONFIRMED)
            detail = detail with { OnlineUrl = null, OnlineUrlHidden = true };
        return detail;
    }

    private async Task<EventDto> DetailAsync(Event e, CancellationToken ct) =>
        EventDto.From(e, await repository.RegistrationCountsAsync(e.TenantId, e.EventId, ct),
            e.Status == EventStatus.CLOSED && await repository.AwaitingOutcomeAsync(e.TenantId, e.EventId, ct));
}
