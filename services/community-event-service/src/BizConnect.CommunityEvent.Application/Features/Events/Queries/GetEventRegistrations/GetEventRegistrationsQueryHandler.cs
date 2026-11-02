using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;
public sealed class GetEventRegistrationsQueryHandler(IParticipantDirectory names, IEventStore repository, IEventRegistrationStore registrationStore, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetEventRegistrationsQuery, PageResult<EventRegistrationDto>>
{
    public async Task<PageResult<EventRegistrationDto>> Handle(GetEventRegistrationsQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var page = message.Page;
        var status = message.Status;
        EventAccessRules.Manage(authorizer, tenant, true);
        if (await repository.FindAsync(tenant, id, ct)is null)
            throw new NotFoundException();
        if ((status is not null && !EnumText.IsDefined<EventRegistrationStatus>(status)))
            throw new ArgumentException("Invalid status.");
        var result = await registrationStore.RegistrationsAsync(id, page, status, ct);
        var directory = await names.ReadAsync(tenant, [], result.Items.Select(r => r.CompanyId).Distinct().ToArray(), ct);
        return result with
        {
            Items = result.Items.Select(r => r with { CompanyName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId)?.CompanyName, AccountName = directory.FirstOrDefault(n => n.AccountId == r.AccountId)?.AccountName }).ToArray()
        };
    }
}
