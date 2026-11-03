using MediatR;

using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox;
// Transport port owns short outbox claim/I/O/ack; no domain workflow service is reintroduced.
public sealed class DispatchMembershipOutboxCommandHandler(IMembershipOutboxPublisher publisher) : IRequestHandler<DispatchMembershipOutboxCommand, bool>
{
    public Task<bool> Handle(DispatchMembershipOutboxCommand request, CancellationToken ct) => publisher.DispatchOneAsync(ct);
}
