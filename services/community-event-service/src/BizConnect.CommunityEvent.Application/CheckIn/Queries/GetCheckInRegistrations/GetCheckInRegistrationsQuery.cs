using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Queries.GetCheckInRegistrations;

public sealed record GetCheckInRegistrationsQuery(Guid Tenant, Guid EventId, PageRequest Page, string? Status, bool? CheckedIn, Guid? Account, Guid? Company) : IRequest<PageResult<RegistrationCheckInDto>>;

public sealed class GetCheckInRegistrationsQueryHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access) : IRequestHandler<GetCheckInRegistrationsQuery, PageResult<RegistrationCheckInDto>>
{
    public async Task<PageResult<RegistrationCheckInDto>> Handle(GetCheckInRegistrationsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var page = message.Page;
        var status = message.Status;
        var checkedIn = message.CheckedIn;
        var account = message.Account;
        var company = message.Company;
        access.Staff(tenant, true);
        if (await events.FindAsync(tenant, eventId, ct) is null) throw new NotFoundException();
        if ((status is not null && !EnumText.IsDefined<EventRegistrationStatus>(status))) throw new ArgumentException("Invalid registration status.");
        return await repository.RegistrationsAsync(eventId, page, status, checkedIn, account, company, ct);
    }
}
