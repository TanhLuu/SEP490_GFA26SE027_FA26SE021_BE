using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.RevokeCheckInToken;

public sealed record RevokeCheckInTokenCommand(Guid Tenant, Guid EventId, Guid Registration, Guid TokenId) : IRequest<bool>;

public sealed class RevokeCheckInTokenCommandHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access,
    TimeProvider clock) : IRequestHandler<RevokeCheckInTokenCommand, bool>
{
    public Task<bool> Handle(RevokeCheckInTokenCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var registration = message.Registration;
        var tokenId = message.TokenId;
        access.Staff(tenant);
        return events.WithLockedAsync(tenant, eventId, async _ =>
        {
            if (await events.RegistrationByIdAsync(eventId, registration, ct) is null) throw new NotFoundException();
            var token = await repository.TokenByIdAsync(registration, tokenId, ct) ?? throw new NotFoundException();
            token.Revoke(clock.GetUtcNow()); return true;
        }, ct);
    }
}
