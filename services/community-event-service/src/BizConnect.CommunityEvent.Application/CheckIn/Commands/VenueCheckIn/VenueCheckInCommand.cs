using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.VenueCheckIn;

/// <summary>The participant scans the venue code: attendance for the caller's own CONFIRMED registration only.</summary>
public sealed record VenueCheckInCommand(Guid Tenant, Guid EventId, VenueCheckInRequest Request) : IRequest<CheckInReceipt>
{
    public override string ToString() => "VenueCheckInCommand { Request = [REDACTED] }";
}

public sealed class VenueCheckInCommandHandler(
    IEventRepository events,
    CheckInAccess access,
    ICurrentActor actor,
    IVenueCodeKey key,
    TimeProvider clock,
    AttendanceRecorder recorder) : IRequestHandler<VenueCheckInCommand, CheckInReceipt>
{
    public async Task<CheckInReceipt> Handle(VenueCheckInCommand message, CancellationToken ct)
    {
        access.Participant(message.Tenant);
        var secret = key.Key ?? throw new EventStateException("Venue check-in is not configured.");
        if (!VenueCodes.Verify(secret, message.Request?.Code, message.Tenant, message.EventId, clock.GetUtcNow()))
            throw new ForbiddenException();
        return await events.WithLockedAsync(message.Tenant, message.EventId, async e =>
        {
            var r = await events.RegistrationAsync(message.EventId, actor.AccountId!.Value, ct) ?? throw new NotFoundException();
            access.Own(r);
            return await recorder.RecordAsync(e, r, "QR", null, clock.GetUtcNow(), ct);
        }, ct);
    }
}
