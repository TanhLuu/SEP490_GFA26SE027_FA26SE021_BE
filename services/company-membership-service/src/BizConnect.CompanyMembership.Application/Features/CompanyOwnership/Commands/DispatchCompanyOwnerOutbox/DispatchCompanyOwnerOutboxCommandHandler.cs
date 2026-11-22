using MediatR;

using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;
// Transport port owns short outbox claim/I/O/ack; no domain workflow service is reintroduced.
public sealed class DispatchCompanyOwnerOutboxCommandHandler(ICompanyOwnerOutboxPublisher publisher) : IRequestHandler<DispatchCompanyOwnerOutboxCommand, bool>
{
    public Task<bool> Handle(DispatchCompanyOwnerOutboxCommand request, CancellationToken ct) => publisher.DispatchOneAsync(ct);
}
