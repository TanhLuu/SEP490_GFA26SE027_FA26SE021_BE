using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.VenueCheckIn;
public sealed class VenueCheckInCommandHandler(IEventRegistrationStore registrationStore, ISender sender, ICurrentActor actor, IVenueCodeKey key, TimeProvider clock, IEventMutationStore mutations, IOutboxStore outbox) : IRequestHandler<VenueCheckInCommand, CheckInReceipt>
{
    public async Task<CheckInReceipt> Handle(VenueCheckInCommand message, CancellationToken ct)
    {
        CheckInRules.Participant(actor, message.Tenant);
        var secret = key.Key ?? throw new EventStateException("Venue check-in is not configured.");
        if (!VenueCodes.Verify(secret, message.Request?.Code, message.Tenant, message.EventId, clock.GetUtcNow()))
            throw new ForbiddenException(EventCodes.InvalidVenueCode);
        var participant = await sender.Send(new ResolveEventParticipantQuery(message.Tenant), ct);
        return await WithEventLockAsync(message.Tenant, message.EventId, async e =>
        {
            EventAccessRules.EnsureEligible(e, participant);
            var r = await registrationStore.RegistrationAsync(message.EventId, actor.AccountId!.Value, ct) ?? throw new NotFoundException();
            CheckInRules.Own(actor, r);
            var at = clock.GetUtcNow();
            if (!VenueCodes.Verify(secret, message.Request?.Code, message.Tenant, message.EventId, at))
                throw new ForbiddenException(EventCodes.InvalidVenueCode);
            return await sender.Send(new RecordAttendanceCommand(e, r, AttendanceMethod.QR, null, at), ct);
        }, ct);
    }

    private Task<T> WithEventLockAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => mutations.InEventLockAsync(tenant, id, async entity =>
    {
        var e = entity ?? throw new BizConnect.CommunityEvent.Application.Common.NotFoundException();
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        var result = await action(e);
        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow()));
        await mutations.FlushAsync(ct);
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        return result;
    }, ct);
}
