using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
public sealed class CancelEventCommandHandler(IEventStore repository, IEventRegistrationStore registrationStore, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, IOutboxStore outbox, ICommunityMaintenanceRunner runner, ILogger<CancelEventCommandHandler> logger) : IRequestHandler<CancelEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CancelEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventAccessRules.Manage(authorizer, tenant);
        var result = await mutations.InEventLockAsync(tenant, id, async entity =>
        {
            var e = entity ?? throw new NotFoundException();
            EventRules.CheckVersion(e, request.Version);
            if (e.Status is not (EventStatus.DRAFT or EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED))
                throw new EventStateException();
            // Once someone has checked in the event has taken place: it can only be completed, not cancelled.
            if (clock.GetUtcNow() >= e.StartsAt && await registrationStore.AnyAttendanceAsync(id, ct))
                throw new EventStateException("The event has already taken place.", "EVENT_ALREADY_HELD");
            // Commit the paid cancellation before contacting Billing. The lifecycle worker resumes it after a restart.
            var now = clock.GetUtcNow();
            EventRules.Cancel(e, request.Reason, now);
            if (e.Status == EventStatus.CANCELLED)
            {
                var registrations = await registrationStore.LifecycleRegistrationsAsync(id, ct);
                foreach (var registration in registrations.Where(r => r.Status != EventRegistrationStatus.CANCELLED))
                {
                    EventRegistrationRules.Cancel(registration, e, now);
                    outbox.Append(CommunityLifecycleMessages.Registration(e, registration, now));
                }
            }
            repository.MarkEventChanged(e);
            await mutations.FlushAsync(ct);
            return e;
        }, ct);
        if (result.Status != EventStatus.CANCELLING)
            return EventDto.From(result);

        // Start closing payment links immediately in a separate transaction. The durable state
        // remains visible to the sweeper even if the HTTP request ends during reconciliation.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await runner.RunEventAsync(tenant, id, clock.GetUtcNow(), deadline.Token);
            return EventDto.From(await repository.FindAsync(tenant, id, deadline.Token) ?? result);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            logger.LogWarning("Cancellation for event {EventId} is pending reconciliation by the lifecycle worker.", id);
            return EventDto.From(result);
        }
    }
}
