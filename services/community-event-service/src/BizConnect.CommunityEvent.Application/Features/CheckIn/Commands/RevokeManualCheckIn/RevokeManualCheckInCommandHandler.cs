using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RevokeManualCheckIn;

public sealed class RevokeManualCheckInCommandHandler(
    IEventMutationStore mutations, IEventRegistrationStore registrations, ICheckInStore checkIns,
    ICommunityAccessAuthorizer authorizer, ICurrentActor actor, TimeProvider clock, IOutboxStore outbox)
    : IRequestHandler<RevokeManualCheckInCommand, bool>
{
    public Task<bool> Handle(RevokeManualCheckInCommand request, CancellationToken ct)
    {
        CheckInRules.Staff(authorizer, request.TenantId);
        if (actor.Role != "ASSOCIATION_ADMIN" || actor.AccountId is not { } admin)
            throw new ForbiddenException(EventCodes.RevokeAdminOnly);

        return mutations.InEventLockAsync(request.TenantId, request.EventId, async entity =>
        {
            var e = entity ?? throw new NotFoundException();
            var registration = await registrations.RegistrationByIdAsync(e.EventId, request.RegistrationId, ct)
                ?? throw new NotFoundException();
            var attendance = await checkIns.AttendanceAsync(e.EventId, registration.RegistrationId, ct);
            var now = clock.GetUtcNow();
            // A stale tab must never revoke a later check-in for this registration.
            if (attendance is null || attendance.AttendanceId != request.AttendanceId ||
                !CheckInPolicy.Accepts(e, registration, now) || now >= e.EndsAt)
                throw new EventStateException(code: "CHECK_IN_REVOCATION_CONFLICT");

            attendance.Revoke(admin, now, request.Reason);
            outbox.Append(CommunityLifecycleMessages.CheckInRevoked(e, registration, now));
            await mutations.FlushAsync(ct);
            return true;
        }, ct);
    }
}
