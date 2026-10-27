using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Queries.GetEventAttendance;

public sealed record GetEventAttendanceQuery(Guid Tenant, Guid EventId, PageRequest Page, string? Method) : IRequest<PageResult<AttendanceDto>>;

public sealed class GetEventAttendanceQueryHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access) : IRequestHandler<GetEventAttendanceQuery, PageResult<AttendanceDto>>
{
    public async Task<PageResult<AttendanceDto>> Handle(GetEventAttendanceQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var page = message.Page;
        var method = message.Method;
        access.Staff(tenant, true);
        if (await events.FindAsync(tenant, eventId, ct) is null) throw new NotFoundException();
        if ((method is not null && !EnumText.IsDefined<AttendanceMethod>(method))) throw new ArgumentException("Invalid method.");
        return await repository.ListAsync(eventId, page, method, ct);
    }
}
