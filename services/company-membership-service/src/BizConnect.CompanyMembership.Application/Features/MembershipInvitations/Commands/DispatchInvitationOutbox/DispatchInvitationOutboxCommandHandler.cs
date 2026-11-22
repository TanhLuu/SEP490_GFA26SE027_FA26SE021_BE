using MediatR;

using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;
// Transport port owns short outbox claim/I/O/ack; no domain workflow service is reintroduced.
public sealed class DispatchInvitationOutboxCommandHandler(IInvitationOutboxPublisher publisher) : IRequestHandler<DispatchInvitationOutboxCommand, bool>
{
    public Task<bool> Handle(DispatchInvitationOutboxCommand request, CancellationToken ct) => publisher.DispatchOneAsync(ct);
}
