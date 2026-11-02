using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetMyAttendance;
public sealed class GetMyAttendanceQueryHandler(IEventStore events, IEventRegistrationStore registrationStore, ICheckInStore repository, ICurrentActor actor) : IRequestHandler<GetMyAttendanceQuery, AttendanceDto?>
{
    public async Task<AttendanceDto?> Handle(GetMyAttendanceQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        CheckInRules.Participant(actor, tenant);
        if (await events.FindAsync(tenant, eventId, ct)is null)
            throw new NotFoundException();
        var r = await registrationStore.RegistrationAsync(eventId, actor.AccountId!.Value, ct) ?? throw new NotFoundException();
        CheckInRules.Own(actor, r);
        var a = await repository.AttendanceAsync(eventId, r.RegistrationId, ct);
        return a is null ? null : AttendanceDto.From(a);
    }
}
