using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.ManualCheckIn;
public sealed class ManualCheckInCommandHandler(IEventRegistrationStore registrationStore, ISender sender, ICurrentActor actor, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, IOutboxStore outbox) : IRequestHandler<ManualCheckInCommand, CheckInReceipt>
{
    public Task<CheckInReceipt> Handle(ManualCheckInCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var registration = message.Registration;
        CheckInRules.Staff(authorizer, tenant);
        return WithEventLockAsync(tenant, eventId, async e =>
        {
            var r = await registrationStore.RegistrationByIdAsync(eventId, registration, ct) ?? throw new NotFoundException();
            var receipt = await sender.Send(new RecordAttendanceCommand(e, r, AttendanceMethod.MANUAL, actor.AccountId, clock.GetUtcNow()), ct);
            if (!receipt.Duplicate)
                outbox.Append(CommunityLifecycleMessages.CheckedIn(e, r, receipt.CheckedInAt, clock.GetUtcNow()));
            return receipt;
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
