using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetEventAttendance;
public sealed class GetEventAttendanceQueryHandler(IEventStore events, ICheckInStore repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetEventAttendanceQuery, PageResult<AttendanceDto>>
{
    public async Task<PageResult<AttendanceDto>> Handle(GetEventAttendanceQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var page = message.Page;
        var method = message.Method;
        CheckInRules.Staff(authorizer, tenant, true);
        if (await events.FindAsync(tenant, eventId, ct)is null)
            throw new NotFoundException();
        if ((method is not null && !EnumText.IsDefined<AttendanceMethod>(method)))
            throw new ArgumentException("Invalid method.");
        return await repository.ListAsync(eventId, page, method, ct);
    }
}
