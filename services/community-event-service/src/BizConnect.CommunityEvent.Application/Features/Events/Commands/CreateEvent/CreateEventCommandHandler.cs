using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
public sealed class CreateEventCommandHandler(IEventStore events, IEventMutationStore mutations, IEventQuotaPolicy quota, ICommunityAccessAuthorizer authorizer, ICurrentActor actor, TimeProvider clock) : IRequestHandler<CreateEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CreateEventCommand command, CancellationToken ct)
    {
        var tenant = command.Tenant;
        EventAccessRules.Manage(authorizer, tenant);
        ct.ThrowIfCancellationRequested();
        var entity = await mutations.InTenantLockAsync(tenant, async cancel =>
        {
            var limit = await quota.LimitAsync(tenant, cancel);
            if (limit is < 0 || limit is { } value && value != decimal.Truncate(value))
                throw new ExternalDependencyUnavailableException();
            var now = clock.GetUtcNow();
            var(from, until) = BizConnect.Time.VietnamTime.Month(now);
            var used = await events.CountCreatedAsync(tenant, from, until, cancel);
            if (limit is { } cap && used >= cap)
                throw new EventQuotaExceededException();
            var e = EventRules.Create(tenant, actor.AccountId!.Value, command.Request, now);
            if (e.TenantId != tenant || e.CreatedAt < from || e.CreatedAt >= until)
                throw new InvalidOperationException("Invalid event admission.");
            events.Add(e);
            await mutations.FlushAsync(cancel);
            return e;
        }, ct);
        return EventDto.From(entity);
    }
}
