using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.ManualCheckIn;

public sealed record ManualCheckInCommand(Guid Tenant, Guid EventId, Guid Registration) : IRequest<CheckInReceipt>;

public sealed class ManualCheckInCommandHandler(
    IEventRepository events,
    CheckInAccess access,
    ICurrentActor actor,
    TimeProvider clock,
    AttendanceRecorder recorder) : IRequestHandler<ManualCheckInCommand, CheckInReceipt>
{
    public Task<CheckInReceipt> Handle(ManualCheckInCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var registration = message.Registration;
        access.Staff(tenant);
        return events.WithLockedAsync(tenant, eventId, async e =>
        {
            var r = await events.RegistrationByIdAsync(eventId, registration, ct) ?? throw new NotFoundException();
            return await recorder.RecordAsync(e, r, AttendanceMethod.MANUAL, actor.AccountId, clock.GetUtcNow(), ct);
        }, ct);
    }
}
