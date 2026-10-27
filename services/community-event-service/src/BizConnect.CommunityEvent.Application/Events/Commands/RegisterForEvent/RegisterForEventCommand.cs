using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.RegisterForEvent;

public sealed record RegisterForEventCommand(Guid Tenant, Guid Id) : IRequest<EventRegistrationDto>;

public sealed class RegisterForEventCommandHandler(
    IEventRepository repository,
    EventAccess access,
    IOutboxRepository outbox,
    TimeProvider clock,
    IEventFeeInvoiceProvisioner invoices) : IRequestHandler<RegisterForEventCommand, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(RegisterForEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var context = await access.ResolveAsync(tenant, ct);
        Guid? invoiceRequestId = null;
        var registration = await repository.WithLockedAsync(tenant, id, async e =>
        {
            EventAccess.EnsureEligible(e, context); e.EnsureRegistrationOpen(clock.GetUtcNow());
            if (await repository.RegistrationAsync(id, context.AccountId, ct) is { Status: not EventRegistrationStatus.CANCELLED }) throw new ConflictException();
            var r = EventRegistration.Create(e, context.AccountId, context.CompanyId, context.MembershipId,
                await repository.OccupiedAsync(id, ct), clock.GetUtcNow());
            repository.AddRegistration(r);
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
        return invoiceRequestId is { } requestId
            ? await invoices.TryProvisionAsync(tenant, requestId, result, ct)
            : result;
    }
}
