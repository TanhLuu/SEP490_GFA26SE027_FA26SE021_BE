using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEventRegistration;
public sealed class CancelEventRegistrationCommandHandler(IEventRegistrationStore registrationStore, ISender sender, IEventPaymentCancellation payments, TimeProvider clock, IEventMutationStore mutations, IOutboxStore outbox) : IRequestHandler<CancelEventRegistrationCommand, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(CancelEventRegistrationCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        var registration = await WithEventLockAsync(tenant, id, async e =>
        {
            var r = await registrationStore.RegistrationAsync(id, context.AccountId, ct) ?? throw new NotFoundException();
            if (r.CompanyId != context.CompanyId)
                throw new NotFoundException();
            EventRegistrationRules.CheckVersion(r, request.Version);
            EventRules.EnsureCanCancelRegistration(e, clock.GetUtcNow());
            if (e.PaymentRequired && r.Status != EventRegistrationStatus.WAITLISTED)
                await payments.CancelUnpaidAsync(tenant, r.RegistrationId, [r.RegistrationId], ct);
            EventRegistrationRules.Cancel(r, e, clock.GetUtcNow());
            return r;
        }, ct);
        return EventRegistrationDto.From(registration);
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
