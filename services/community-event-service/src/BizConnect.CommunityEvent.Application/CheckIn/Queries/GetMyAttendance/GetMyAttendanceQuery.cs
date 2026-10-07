using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Queries.GetMyAttendance;

public sealed record GetMyAttendanceQuery(Guid Tenant, Guid EventId) : IRequest<AttendanceDto?>;

public sealed class GetMyAttendanceQueryHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access,
    ICurrentActor actor) : IRequestHandler<GetMyAttendanceQuery, AttendanceDto?>
{
    public async Task<AttendanceDto?> Handle(GetMyAttendanceQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        access.Participant(tenant);
        if (await events.FindAsync(tenant, eventId, ct) is null) throw new NotFoundException();
        var r = await events.RegistrationAsync(eventId, actor.AccountId!.Value, ct) ?? throw new NotFoundException();
        access.Own(r);
        var a = await repository.AttendanceAsync(eventId, r.RegistrationId, ct);
        return a is null ? null : AttendanceDto.From(a);
    }
}
