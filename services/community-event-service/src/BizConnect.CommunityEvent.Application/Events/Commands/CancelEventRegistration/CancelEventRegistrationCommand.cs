using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Commands.CancelEventRegistration;

public sealed record CancelEventRegistrationCommand(Guid Tenant, Guid Id, EventVersionRequest Request) : IRequest<EventRegistrationDto>;

public sealed class CancelEventRegistrationCommandHandler(
    IEventRepository repository,
    EventAccess access,
    IEventPaymentCancellation payments,
    TimeProvider clock) : IRequestHandler<CancelEventRegistrationCommand, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(CancelEventRegistrationCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        var context = await access.ResolveAsync(tenant, ct);
        var registration = await repository.WithLockedAsync(tenant, id, async e =>
        {
            var r = await repository.RegistrationAsync(id, context.AccountId, ct) ?? throw new NotFoundException();
            if (r.CompanyId != context.CompanyId) throw new NotFoundException();
            r.CheckVersion(request.Version);
            e.EnsureCanCancelRegistration(clock.GetUtcNow());
            if (e.PaymentRequired && r.Status != EventRegistrationStatus.WAITLISTED) await payments.CancelUnpaidAsync(tenant, r.RegistrationId, [r.RegistrationId], ct);
            r.Cancel(e, clock.GetUtcNow());
            return r;
        }, ct);
        return EventRegistrationDto.From(registration);
    }
}
