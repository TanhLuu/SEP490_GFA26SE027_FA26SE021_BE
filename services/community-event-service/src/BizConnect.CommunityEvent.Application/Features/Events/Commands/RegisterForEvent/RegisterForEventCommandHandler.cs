using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
public sealed class RegisterForEventCommandHandler(IEventRegistrationStore registrationStore, ISender sender, IOutboxStore outbox, TimeProvider clock, IEventFeeInvoiceProvisioner invoices, IEventMutationStore mutations, IEventStore events, IEventBillingClient billing) : IRequestHandler<RegisterForEventCommand, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(RegisterForEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        // Asked before the seat is held: the association's account may have been locked after the event was published.
        var receivable = await events.FindAsync(tenant, id, ct) is not { PaymentRequired: true } || await billing.CanReceiveAsync(tenant, ct);
        Guid? invoiceRequestId = null;
        var registration = await WithEventLockAsync(tenant, id, async e =>
        {
            EventAccessRules.EnsureCanRegister(e, context);
            EventRules.EnsureRegistrationOpen(e, clock.GetUtcNow());
            if (await registrationStore.RegistrationAsync(id, context.AccountId, ct)is { Status: not EventRegistrationStatus.CANCELLED })
                throw new ConflictException();
            if (e.PaymentRequired && !receivable)
                throw new EventStateException("The association has no payout account in use.", "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
            var r = EventRegistrationRules.Create(e, context.AccountId, context.CompanyId, context.MembershipId, await registrationStore.OccupiedAsync(id, ct), clock.GetUtcNow());
            registrationStore.AddRegistration(r);
            if (r.Status == EventRegistrationStatus.PENDING_PAYMENT)
            {
                var request = EventFeeMessages.Request(e, r);
                invoiceRequestId = request.EventId;
                outbox.Append(request);
            }

            return r;
        }, ct);
        var result = EventRegistrationDto.From(registration);
        // The registration and durable request have committed before contacting Billing.
        return invoiceRequestId is { } requestId ? await invoices.TryProvisionAsync(tenant, requestId, result, ct) : result;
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
