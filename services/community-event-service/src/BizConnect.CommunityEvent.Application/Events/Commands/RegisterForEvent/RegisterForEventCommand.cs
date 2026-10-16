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
    TimeProvider clock) : IRequestHandler<RegisterForEventCommand, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(RegisterForEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var context = await access.ResolveAsync(tenant, ct);
        var registration = await repository.WithLockedAsync(tenant, id, async e =>
        {
            EventAccess.EnsureEligible(e, context); e.EnsureRegistrationOpen(clock.GetUtcNow());
            if (await repository.RegistrationAsync(id, context.AccountId, ct) is { Status: not "CANCELLED" }) throw new ConflictException();
            var r = EventRegistration.Create(e, context.AccountId, context.CompanyId, context.MembershipId,
                await repository.OccupiedAsync(id, ct), clock.GetUtcNow());
            repository.AddRegistration(r);
            if (r.Status == "PENDING_PAYMENT") outbox.Append(EventFeeMessages.Request(e, r));
            return r;
        }, ct);
        return EventRegistrationDto.From(registration);
    }
}
