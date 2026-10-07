using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.IssueCheckInToken;

public sealed record IssueCheckInTokenCommand(Guid Tenant, Guid EventId, Guid? Registration) : IRequest<TokenReceipt>;

public sealed class IssueCheckInTokenCommandHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access,
    ICurrentActor actor,
    TimeProvider clock) : IRequestHandler<IssueCheckInTokenCommand, TokenReceipt>
{
    public async Task<TokenReceipt> Handle(IssueCheckInTokenCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var registration = message.Registration;
        if (registration is null) access.Participant(tenant); else access.Staff(tenant);
        return await events.WithLockedAsync(tenant, eventId, async e =>
        {
            var r = registration is null ? await events.RegistrationAsync(eventId, actor.AccountId!.Value, ct) : await events.RegistrationByIdAsync(eventId, registration.Value, ct);
            if (r is null) throw new NotFoundException();
            if (registration is null) access.Own(r);
            var now = clock.GetUtcNow();
            if (!CheckInPolicy.Eligible(e, r) || now > e.EndsAt) throw new EventStateException();
            await repository.RevokeAsync(r.RegistrationId, now, ct);
            var secret = CheckInSecrets.Generate();
            repository.AddToken(CheckInToken.Issue(r.RegistrationId, secret.Hash, now, e.EndsAt));
            return new TokenReceipt(secret.Token, e.EndsAt);
        }, ct);
    }
}
