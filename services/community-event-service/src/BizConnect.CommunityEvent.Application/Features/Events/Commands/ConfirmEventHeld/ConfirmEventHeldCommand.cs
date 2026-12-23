using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.ConfirmEventHeld;
/// <summary>The Association Admin states that a paid event that ended during a suspension did take place.</summary>
public sealed record ConfirmEventHeldCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : ICommand<EventDto>, IAllowedWhileSuspended;

public sealed class ConfirmEventHeldCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventMutationStore mutations, IOutboxStore outbox,
    ICommunityAccessAuthorizer authorizer, ICurrentActor actor, TimeProvider clock) : IRequestHandler<ConfirmEventHeldCommand, EventDto>
{
    public Task<EventDto> Handle(ConfirmEventHeldCommand command, CancellationToken ct)
    {
        EventAccessRules.Manage(authorizer, command.Tenant);
        if (actor.Role != "ASSOCIATION_ADMIN" || actor.AccountId is not { } account)
            throw new ForbiddenException("EVENT_OUTCOME_ADMIN_ONLY");
        return mutations.InEventLockAsync(command.Tenant, command.Id, async entity =>
        {
            var e = entity ?? throw new NotFoundException();
            if (!await events.AwaitingOutcomeAsync(command.Tenant, command.Id, ct))
                throw new EventStateException("The event is not awaiting confirmation.", "EVENT_NOT_AWAITING_OUTCOME");
            EventRules.CheckVersion(e, command.Request.Version);
            var now = clock.GetUtcNow();
            EventRules.Transition(e, "complete", now);
            events.MarkEventChanged(e);
            events.RecordOutcome(e, EventOutcomes.ConfirmedHeld, account, now);
            var payers = (await registrations.LifecycleRegistrationsAsync(e.EventId, ct))
                .Where(r => r.Status == EventRegistrationStatus.CONFIRMED).Select(r => r.AccountId).Distinct().ToArray();
            if (payers.Length > 0)
                outbox.Append(CommunityLifecycleMessages.EventConfirmedHeld(e, payers, now));
            await mutations.FlushAsync(ct);
            return EventDto.From(e, await events.RegistrationCountsAsync(e.TenantId, e.EventId, ct));
        }, ct);
    }
}
