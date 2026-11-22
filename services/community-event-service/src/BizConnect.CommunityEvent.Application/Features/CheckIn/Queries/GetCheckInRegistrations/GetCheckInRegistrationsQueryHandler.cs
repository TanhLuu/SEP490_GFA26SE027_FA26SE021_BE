using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetCheckInRegistrations;
public sealed class GetCheckInRegistrationsQueryHandler(IParticipantDirectory names, IEventStore events, ICheckInStore repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetCheckInRegistrationsQuery, PageResult<RegistrationCheckInDto>>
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
        CheckInRules.Staff(authorizer, tenant, true);
        if (await events.FindAsync(tenant, eventId, ct)is null)
            throw new NotFoundException();
        if ((status is not null && !EnumText.IsDefined<EventRegistrationStatus>(status)))
            throw new ArgumentException("Invalid registration status.");
        var result = await repository.RegistrationsAsync(eventId, page, status, checkedIn, account, company, ct);
        var directory = await names.ReadAsync(tenant, [], result.Items.Select(r => r.CompanyId).Distinct().ToArray(), ct);
        return result with
        {
            Items = result.Items.Select(r => r with { CompanyName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId)?.CompanyName, AccountName = directory.FirstOrDefault(n => n.AccountId == r.AccountId)?.AccountName }).ToArray()
        };
    }
}
