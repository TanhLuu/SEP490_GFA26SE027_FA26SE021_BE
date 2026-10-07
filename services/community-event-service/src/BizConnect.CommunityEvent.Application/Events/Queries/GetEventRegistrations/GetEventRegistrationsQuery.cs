using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetEventRegistrations;

public sealed record GetEventRegistrationsQuery(Guid Tenant, Guid Id, PageRequest Page, string? Status) : IRequest<PageResult<EventRegistrationDto>>;

public sealed class GetEventRegistrationsQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetEventRegistrationsQuery, PageResult<EventRegistrationDto>>
{
    public async Task<PageResult<EventRegistrationDto>> Handle(GetEventRegistrationsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var page = message.Page;
        var status = message.Status;
        access.Manage(tenant, true);
        if (await repository.FindAsync(tenant, id, ct) is null) throw new NotFoundException();
        if (status is not null and not ("PENDING_PAYMENT" or "CONFIRMED" or "CANCELLED" or "WAITLISTED" or "REJECTED")) throw new ArgumentException("Invalid status.");
        return await repository.RegistrationsAsync(id, page, status, ct);
    }
}
